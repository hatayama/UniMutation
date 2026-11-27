using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// Runs Packages/src/Tools~/watchdog.sh, the watchdog the C# one replaces.
    /// </summary>
    internal sealed class ShellWatchdog : IWatchdogUnderTest
    {
        private const int TimeoutMilliseconds = 300_000;

        public int Run(
            string unity,
            string project,
            string output,
            int staleSeconds,
            int graceSeconds,
            int memoryLimitMb,
            bool stopAfterPrepare,
            IReadOnlyList<string> unityArguments,
            IReadOnlyDictionary<string, string> environment)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("/bin/sh")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.ArgumentList.Add(Path.Combine(RepoPaths.Root(), "Packages", "src", "Tools~", "watchdog.sh"));
            startInfo.ArgumentList.Add(unity);
            startInfo.ArgumentList.Add(project);
            startInfo.ArgumentList.Add(output);
            startInfo.ArgumentList.Add(staleSeconds.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(graceSeconds.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(memoryLimitMb.ToString(CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(stopAfterPrepare ? "1" : "0");
            startInfo.ArgumentList.Add("--");
            foreach (string argument in unityArguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            foreach (KeyValuePair<string, string> variable in environment)
            {
                startInfo.Environment[variable.Key] = variable.Value;
            }

            StringBuilder lines = new StringBuilder();
            using Process process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, line) => Append(lines, line.Data);
            process.ErrorDataReceived += (_, line) => Append(lines, line.Data);
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit(TimeoutMilliseconds))
            {
                process.Kill(true);
                Assert.Fail("watchdog.sh did not finish:\n" + lines);
            }

            process.WaitForExit();
            return process.ExitCode;
        }

        private static void Append(StringBuilder lines, string? line)
        {
            if (line == null)
            {
                return;
            }

            lock (lines)
            {
                lines.AppendLine(line);
            }
        }
    }
}
