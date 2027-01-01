using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace UniMutation.Launcher.Tests.TestSupport
{
    /// <summary>
    /// Runs the package's entry script for this OS, for what it does before there is a launcher.
    /// </summary>
    internal static class EntryScriptRun
    {
        public static readonly string Tools = Path.Combine(RepoPaths.Root(), "Packages", "src", "Tools~");

        public static (int Code, string Output, string Errors) Run(IEnumerable<string> args, IReadOnlyDictionary<string, string> environment)
        {
            bool windows = OperatingSystem.IsWindows();
            string[] script = windows
                ? new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(Tools, "uni-mutation.ps1") }
                : new[] { Path.Combine(Tools, "uni-mutation.sh") };
            ProcessStartInfo startInfo = new ProcessStartInfo(windows ? "powershell.exe" : "/bin/sh")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in script.Concat(args))
            {
                startInfo.ArgumentList.Add(argument);
            }

            foreach ((string name, string value) in environment)
            {
                startInfo.Environment[name] = value;
            }

            using Process process = Process.Start(startInfo)!;
            // Both at once, so that neither pipe fills up while the other is read.
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output.Result, errors);
        }
    }
}
