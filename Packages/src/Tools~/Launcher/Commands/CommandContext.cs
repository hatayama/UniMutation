using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// What every command works with: the options, the Unity binary, the project and its session, and the outputs. It
    /// also holds the steps several commands share.
    /// </summary>
    internal sealed class CommandContext
    {
        public const string ExecuteMethod = "UniMutation.Editor.UniMutationCommand.Run";

        private const string OutcomesFileName = "outcomes.tsv";

        // A closing Editor that is still there after this long is left to the watchdog's project lock retry.
        private static readonly TimeSpan WaitForPidLimit = TimeSpan.FromSeconds(120);

        private CommandContext(
            LauncherOptions options, string unity, string projectRoot, TextWriter output, TextWriter errors, StopRequest stop)
        {
            Options = options;
            Unity = unity;
            ProjectRoot = projectRoot;
            Session = new SessionFiles(projectRoot);
            Out = output;
            Errors = errors;
            Stop = stop;
            Entry = EntryScript();
        }

        public LauncherOptions Options { get; }

        public string Unity { get; }

        /// <summary>
        /// The project folder as an absolute path without a trailing separator.
        /// </summary>
        public string ProjectRoot { get; }

        public SessionFiles Session { get; }

        public TextWriter Out { get; }

        public TextWriter Errors { get; }

        public StopRequest Stop { get; }

        /// <summary>
        /// Tells the time in whole Unix seconds.
        /// </summary>
        public Func<long> UnixSeconds { get; } = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>
        /// How the user starts this launcher, for the commands it suggests.
        /// </summary>
        public string Entry { get; }

        /// <summary>
        /// How the user starts the launcher in this environment.
        /// </summary>
        public static string EntryScript()
        {
            // The entry scripts name themselves here, so the commands this launcher suggests can be pasted as they are.
            string? entry = Environment.GetEnvironmentVariable("UNIMUTATION_ENTRY");
            return string.IsNullOrEmpty(entry) ? "uni-mutation" : entry;
        }

        /// <summary>
        /// Checks what every command needs, --unity and an existing --project folder, before anything is changed.
        /// </summary>
        public static CommandContext Create(LauncherOptions options, TextWriter output, TextWriter errors, StopRequest stop)
        {
            if (string.IsNullOrEmpty(options.Unity))
            {
                throw new UsageException(options.Command + " needs --unity");
            }

            if (string.IsNullOrEmpty(options.Project))
            {
                throw new UsageException(options.Command + " needs --project");
            }

            string project = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Project));
            if (!Directory.Exists(project))
            {
                throw new UsageException("no project folder at " + project);
            }

            return new CommandContext(options, options.Unity, project, output, errors, stop);
        }

        /// <summary>
        /// The command line that runs this launcher's command of the given name on the same Unity and project.
        /// </summary>
        public string EntryCommand(string command)
        {
            return Entry + " " + command + " --unity \"" + Unity + "\" --project \"" + ProjectRoot + "\"";
        }

        public void Require(string? value, string option)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new UsageException(Options.Command + " needs " + option);
            }
        }

        public bool SessionExists()
        {
            return Directory.Exists(Session.SessionDirectory);
        }

        /// <summary>
        /// Tells the user that a session is already there and how to deal with it, and returns the exit code for it.
        /// </summary>
        public int RefuseExistingSession()
        {
            string reason = "a session is already in " + Session.SessionDirectory + "; resume it, or restore it with: "
                + EntryCommand("restore");
            Errors.WriteLine("uni-mutation: " + reason);
            AfterWatchdog.EndedEarly(this, ExitCodes.SessionConflict, reason);
            return ExitCodes.SessionConflict;
        }

        public string DefaultOutput()
        {
            return Path.Combine(ProjectRoot, "Library", "UniMutation", "reports", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        }

        /// <summary>
        /// The absolute path of the earlier report whose missed mutants are to run, relative to the current folder when given
        /// relative, or null when the option is not given. Refuses a folder without a report, before an Editor is launched for it.
        /// </summary>
        public string? EarlierReport()
        {
            if (Options.OnlyMissed == null)
            {
                return null;
            }

            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Options.OnlyMissed));
            if (!File.Exists(Path.Combine(folder, OutcomesFileName)))
            {
                throw new UsageException("--only-missed needs the output folder of a finished run, with its " + OutcomesFileName + ": " + folder);
            }

            return folder;
        }

        /// <summary>
        /// The absolute output folder, relative to the current folder when given relative. Refuses one that already
        /// holds files, so reports are never mixed or overwritten, and one that a file in its path keeps from being
        /// created. Creates it when asked.
        /// </summary>
        public string PrepareOutput(bool create)
        {
            string output = Path.GetFullPath(string.IsNullOrEmpty(Options.Output) ? DefaultOutput() : Options.Output);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            {
                throw new UsageException("the output folder is not empty: " + output);
            }

            string? file = FileInThePath(output);
            if (file != null)
            {
                throw new UsageException("the output folder cannot be created, a file is in its path: " + file);
            }

            if (!create)
            {
                return output;
            }

            try
            {
                Directory.CreateDirectory(output);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                throw new UsageException("the output folder cannot be created: " + output + ": " + exception.Message);
            }

            return output;
        }

        // The part of the folder's path that exists nearest to it, when that part is a file.
        private static string? FileInThePath(string folder)
        {
            string? part = folder;
            while (!string.IsNullOrEmpty(part) && !Directory.Exists(part))
            {
                if (File.Exists(part))
                {
                    return part;
                }

                part = Path.GetDirectoryName(part);
            }

            return null;
        }

        /// <summary>
        /// The arguments every batchmode Editor gets.
        /// </summary>
        public List<string> BatchArguments()
        {
            // Burst cannot compile the mutant switch that a mutant in a Burst job calls, so Burst's jobs run as managed
            // code during a run. A project without the Burst package ignores the argument.
            List<string> arguments = new List<string> { "-batchmode", "--burst-disable-compilation" };
            if (Options.NoGraphics)
            {
                arguments.Add("-nographics");
            }

            arguments.Add("-projectPath");
            arguments.Add(ProjectRoot);
            return arguments;
        }

        /// <summary>
        /// Waits for the process given by --wait-for-pid to end, such as the Editor window that started this run, or for a stop.
        /// </summary>
        public void WaitForPid()
        {
            if (Options.WaitForPid == null)
            {
                return;
            }

            DateTime deadline = DateTime.UtcNow + WaitForPidLimit;
            while (DateTime.UtcNow < deadline && IsRunning(Options.WaitForPid.Value) && !Stop.IsRequested)
            {
                Stop.WaitFor(1000);
            }
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}
