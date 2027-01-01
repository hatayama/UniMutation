using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using UniMutation.Launcher.Commands;

namespace UniMutation.Launcher.Tests.TestSupport
{
    /// <summary>
    /// A fresh fake project in a temporary folder, with the fake Unity as the Editor, to run launcher commands on.
    /// </summary>
    internal sealed class LauncherFixture : IDisposable
    {
        private readonly Dictionary<string, string?> previousEnvironment = new Dictionary<string, string?>();

        public LauncherFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), "unimutation-launcher-tests", Guid.NewGuid().ToString("N"));
            Project = Path.Combine(Root, "project");
            Directory.CreateDirectory(Project);
            Unity = RepoPaths.FakeUnity();
            SetEnvironment("FAKE_UNITY_CASE", "done-marker");
            SetEnvironment("FAKE_WORKER_RESULT", "");
            SetEnvironment("UNIMUTATION_ENTRY", "");
            SetEnvironment("UNIMUTATION_PACKAGE", "");
        }

        public string Root { get; }

        public string Project { get; }

        public string Unity { get; }

        public string Session => Path.Combine(Project, "Library", "UniMutation", "session");

        public string LastRun => Path.Combine(Project, "Library", "UniMutation", "last-run.json");

        public string FakeArgs => Path.Combine(Project, "Library", "UniMutation", "fake-args");

        public string FakeReopened => Path.Combine(Project, "Library", "UniMutation", "fake-reopened");

        /// <summary>"yes" or "no": whether the record-last-run case saw the previous run's record while it ran.</summary>
        public string FakeLastRunSeen => Path.Combine(Project, "Library", "UniMutation", "fake-last-run-seen");

        /// <summary>How often the fake Unity was launched as the Editor.</summary>
        public int FakeLaunches => int.Parse(File.ReadAllText(Path.Combine(Session, "fake-count")));

        /// <summary>The stop request of every launcher this fixture runs.</summary>
        public StopRequest Stop { get; } = new StopRequest();

        /// <summary>
        /// A copy of the fake Unity of this fixture's own, for a case that renames its executable.
        /// </summary>
        public string CopyOfUnity()
        {
            string folder = Path.Combine(Root, "unity-copy");
            Directory.CreateDirectory(folder);
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(Unity)!))
            {
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            }

            return Path.Combine(folder, Path.GetFileName(Unity));
        }

        /// <summary>
        /// Leaves the record of a run that finished earlier, which the window would show as the last run.
        /// </summary>
        public void PreviousRunRecord()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastRun)!);
            File.WriteAllText(LastRun, "{\"exitCode\":0,\"outputDirectory\":\"<EARLIER>\",\"finishedAtUtc\":\"\",\"message\":\"\"}");
        }

        /// <summary>
        /// Sets a variable for the test process and the processes it starts, and puts the old value back on dispose.
        /// </summary>
        public void SetEnvironment(string name, string value)
        {
            if (!previousEnvironment.ContainsKey(name))
            {
                previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
            }

            Environment.SetEnvironmentVariable(name, value);
        }

        /// <summary>
        /// Runs the launcher with the fake Unity and this project added after the given arguments.
        /// </summary>
        public LauncherResult Run(params string[] args)
        {
            return RunRaw(args.Concat(new[] { "--unity", Unity, "--project", Project }).ToArray());
        }

        /// <summary>
        /// Runs the launcher as <see cref="Run"/> does, and asks it to stop some time after the condition has become true.
        /// </summary>
        public LauncherResult RunAndStop(Func<bool> condition, int millisecondsAfter, params string[] args)
        {
            Thread asking = new Thread(() =>
            {
                while (!condition())
                {
                    Thread.Sleep(20);
                }

                Thread.Sleep(millisecondsAfter);
                Stop.Request();
            });
            asking.IsBackground = true;
            asking.Start();
            return Run(args);
        }

        /// <summary>
        /// Runs the launcher with exactly the given arguments.
        /// </summary>
        public LauncherResult RunRaw(params string[] args)
        {
            StringWriter output = new StringWriter();
            StringWriter errors = new StringWriter();
            int code = LauncherApp.Run(args, output, errors, Stop);
            return new LauncherResult(code, output.ToString(), errors.ToString());
        }

        /// <summary>
        /// The command context run would get for the given arguments, for calling a command's parts directly.
        /// </summary>
        public CommandContext Context(TextWriter output, TextWriter errors, params string[] args)
        {
            LauncherOptions options = LauncherOptions.Parse(args.Concat(new[] { "--unity", Unity, "--project", Project }).ToArray());
            return CommandContext.Create(options, output, errors, Stop);
        }

        /// <summary>
        /// A session folder with a manifest, as if the target were mutated, whose restore runs the fake worker.
        /// </summary>
        public void MutatedSession()
        {
            Directory.CreateDirectory(Session);
            File.WriteAllText(Path.Combine(Session, "manifest.json"), "");
            File.WriteAllLines(Path.Combine(Session, "worker-command.txt"), new[] { Unity, "worker" });
        }

        /// <summary>
        /// Adds the state of a run that has recorded some mutants, and returns the output folder it was started with.
        /// </summary>
        public string StateWithResults()
        {
            string output = Path.Combine(Root, "out");
            File.WriteAllText(
                Path.Combine(Session, "state.json"), JsonSerializer.Serialize(new { schemaVersion = 1, recorded = 3, outputDirectory = output }));
            return output;
        }

        public string[] ReadFakeArgs()
        {
            return File.Exists(FakeArgs) ? File.ReadAllLines(FakeArgs) : new string[0];
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, string?> variable in previousEnvironment)
            {
                Environment.SetEnvironmentVariable(variable.Key, variable.Value);
            }

            try
            {
                Directory.Delete(Root, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// The launcher's exit code and what it wrote.
    /// </summary>
    internal sealed class LauncherResult
    {
        public LauncherResult(int code, string output, string errors)
        {
            Code = code;
            Output = output;
            Errors = errors;
        }

        public int Code { get; }

        public string Output { get; }

        public string Errors { get; }

        public override string ToString()
        {
            return "exit " + Code + "\nstdout:\n" + Output + "\nstderr:\n" + Errors;
        }
    }
}
