using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UniMutation.Editor.Worker;
using UnityEngine;

namespace UniMutation.Editor.Entry
{
    /// <summary>
    /// Starts the launcher's entry script from the Editor.
    /// </summary>
    internal static class LauncherProcess
    {
        // The first check also builds the launcher, which takes a while on a cold machine.
        private const int CheckTimeoutSeconds = 300;

        // nohup and & take the run out of the Editor's process group, and the log gives its output somewhere to go once
        // the Editor that started it has closed.
        private const string DetachScript = "nohup /bin/sh \"$0\" \"$@\" > \"$UNIMUTATION_WINDOW_LOG\" 2>&1 < /dev/null &";

        /// <summary>
        /// <paramref name="args"/> as the one argument string of a process, so that the process gets each one whole.
        /// </summary>
        /// <exception cref="ArgumentException">On Windows, an argument contains a double quote, which cannot be passed whole.</exception>
        public static string Arguments(RuntimePlatform platform, IReadOnlyList<string> args)
        {
            return platform == RuntimePlatform.WindowsEditor ? WindowsArguments(args) : PosixArguments(args);
        }

        /// <summary>
        /// The entry script with <paramref name="launcherArgs"/>: uni-mutation.ps1 with Windows PowerShell on Windows, and
        /// uni-mutation.sh with sh elsewhere.
        /// </summary>
        public static (string FileName, IReadOnlyList<string> Arguments) Command(
            RuntimePlatform platform, string toolsDirectory, IReadOnlyList<string> launcherArgs)
        {
            if (platform == RuntimePlatform.WindowsEditor)
            {
                List<string> powerShell = new List<string> { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(toolsDirectory, "uni-mutation.ps1") };
                powerShell.AddRange(launcherArgs);
                return ("powershell.exe", powerShell);
            }

            List<string> sh = new List<string> { Path.Combine(toolsDirectory, "uni-mutation.sh") };
            sh.AddRange(launcherArgs);
            return ("/bin/sh", sh);
        }

        /// <summary>
        /// The entry script started so that it outlives the Editor. On macOS and Linux it runs in the background with its
        /// output in the file the UNIMUTATION_WINDOW_LOG variable names.
        /// </summary>
        public static (string FileName, IReadOnlyList<string> Arguments) DetachedCommand(
            RuntimePlatform platform, string toolsDirectory, IReadOnlyList<string> launcherArgs)
        {
            if (platform == RuntimePlatform.WindowsEditor)
            {
                return Command(platform, toolsDirectory, launcherArgs);
            }

            List<string> args = new List<string> { "-c", DetachScript, Path.Combine(toolsDirectory, "uni-mutation.sh") };
            args.AddRange(launcherArgs);
            return ("/bin/sh", args);
        }

        /// <summary>
        /// Runs the entry script with <paramref name="launcherArgs"/> to the end and collects its exit code and output.
        /// </summary>
        /// <exception cref="WorkerTimeoutException">The script was still running after 300 seconds; it is killed.</exception>
        public static WorkerProcessResult RunCheck(RuntimePlatform platform, string toolsDirectory, IReadOnlyList<string> launcherArgs)
        {
            (string fileName, IReadOnlyList<string> arguments) = Command(platform, toolsDirectory, launcherArgs);
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = Arguments(platform, arguments),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using Process process = Process.Start(startInfo);
            // Both outputs are drained while the process runs; reading one to the end first would block once the
            // other's pipe is full.
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(CheckTimeoutSeconds * 1000))
            {
                process.Kill();
                process.WaitForExit();
                throw new WorkerTimeoutException(fileName + " did not exit within " + CheckTimeoutSeconds + " seconds.");
            }

            process.WaitForExit();
            return new WorkerProcessResult(process.ExitCode, standardOutput.Result, standardError.Result);
        }

        /// <summary>
        /// Starts the entry script with <paramref name="launcherArgs"/> so that it keeps running after the Editor closes,
        /// and returns without waiting. On macOS and Linux its output goes to <paramref name="logPath"/>.
        /// </summary>
        public static void StartDetached(RuntimePlatform platform, string toolsDirectory, IReadOnlyList<string> launcherArgs, string logPath)
        {
            (string fileName, IReadOnlyList<string> arguments) = DetachedCommand(platform, toolsDirectory, launcherArgs);
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = Arguments(platform, arguments),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.EnvironmentVariables["UNIMUTATION_WINDOW_LOG"] = logPath;
            using Process process = Process.Start(startInfo);
        }

        private static string WindowsArguments(IReadOnlyList<string> args)
        {
            string quote = args.FirstOrDefault(argument => argument.Contains("\""));
            if (quote != null)
            {
                throw new ArgumentException("An argument contains a double quote: " + quote);
            }

            return string.Join(" ", args.Select(argument => "\"" + WithTrailingBackslashesDoubled(argument) + "\""));
        }

        // Windows reads backslashes in front of a double quote as escapes, so the ones in front of the closing quote are
        // doubled to stay backslashes, as in a folder path ending with one.
        private static string WithTrailingBackslashesDoubled(string argument)
        {
            int trailing = argument.Length - argument.TrimEnd('\\').Length;
            return argument + new string('\\', trailing);
        }

        // Mono on macOS and Linux splits the argument string the way a POSIX shell would, so single quotes keep every
        // character as it is, and a single quote inside is closed, escaped and reopened.
        private static string PosixArguments(IReadOnlyList<string> args)
        {
            return string.Join(" ", args.Select(argument => "'" + argument.Replace("'", "'\\''") + "'"));
        }
    }
}
