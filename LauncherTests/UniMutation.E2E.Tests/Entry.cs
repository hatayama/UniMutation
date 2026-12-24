using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// Runs the package's entry script for this OS, as a user would: uni-mutation.ps1 with Windows PowerShell on Windows,
    /// uni-mutation.sh with sh elsewhere.
    /// </summary>
    internal static class Entry
    {
        /// <summary>
        /// Runs the entry script with the given arguments and waits for it. Past the timeout the script and everything
        /// it started are killed and the test fails.
        /// </summary>
        public static EntryResult Run(IReadOnlyList<string> args, TimeSpan timeout)
        {
            using EntryProcess entry = Start(args);
            if (!entry.WaitForExit(timeout))
            {
                entry.Kill();
                Assert.Fail("the entry script did not finish in " + timeout + ":\n" + entry.Output());
            }

            return new EntryResult(entry.ExitCode, entry.Output());
        }

        /// <summary>
        /// Starts the entry script with the given arguments without waiting for it.
        /// </summary>
        public static EntryProcess Start(IReadOnlyList<string> args)
        {
            string tools = Path.Combine(E2EEnvironment.Project(), "Packages", "src", "Tools~");
            ProcessStartInfo startInfo;
            if (OperatingSystem.IsWindows())
            {
                startInfo = new ProcessStartInfo("powershell.exe");
                startInfo.ArgumentList.Add("-NoProfile");
                startInfo.ArgumentList.Add("-ExecutionPolicy");
                startInfo.ArgumentList.Add("Bypass");
                startInfo.ArgumentList.Add("-File");
                startInfo.ArgumentList.Add(Path.Combine(tools, "uni-mutation.ps1"));
            }
            else
            {
                startInfo = new ProcessStartInfo("/bin/sh");
                startInfo.ArgumentList.Add(Path.Combine(tools, "uni-mutation.sh"));
            }

            foreach (string argument in args)
            {
                startInfo.ArgumentList.Add(argument);
            }

            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            return new EntryProcess(Process.Start(startInfo)!);
        }
    }

    /// <summary>
    /// A started entry script. Its standard output and error are read as they come, so a chatty run never blocks on a
    /// full pipe, and are kept in the order they arrived.
    /// </summary>
    internal sealed class EntryProcess : IDisposable
    {
        private readonly Process process;
        private readonly StringBuilder output = new StringBuilder();
        private readonly object gate = new object();

        public EntryProcess(Process process)
        {
            this.process = process;
            process.OutputDataReceived += (sender, line) => Append(line.Data);
            process.ErrorDataReceived += (sender, line) => Append(line.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public bool HasExited => process.HasExited;

        public int ExitCode => process.ExitCode;

        public bool WaitForExit(TimeSpan timeout)
        {
            if (!process.WaitForExit(timeout))
            {
                return false;
            }

            // The parameterless wait also waits for the last redirected lines.
            process.WaitForExit();
            return true;
        }

        /// <summary>
        /// Kills the entry script and every process it started: the launcher, the Editor and the worker.
        /// </summary>
        public void Kill()
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
                // It had exited already.
            }

            process.WaitForExit();
        }

        /// <summary>
        /// Sends the launcher the signal of the kill command. The entry script has become the launcher by the time an Editor runs.
        /// </summary>
        public void AskToStop()
        {
            using Process kill = Process.Start("kill", "-TERM " + process.Id);
            kill.WaitForExit();
        }

        public string Output()
        {
            lock (gate)
            {
                return output.ToString();
            }
        }

        public void Dispose()
        {
            process.Dispose();
        }

        private void Append(string? line)
        {
            if (line == null)
            {
                return;
            }

            lock (gate)
            {
                output.AppendLine(line);
            }
        }
    }

    /// <summary>
    /// How an entry script ended, and what it wrote to its standard output and error.
    /// </summary>
    internal sealed class EntryResult
    {
        public EntryResult(int code, string output)
        {
            Code = code;
            Output = output;
        }

        public int Code { get; }

        public string Output { get; }
    }
}
