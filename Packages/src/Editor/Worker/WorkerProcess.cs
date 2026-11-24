using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// Runs a process to the end and collects its exit code and output.
    /// </summary>
    internal static class WorkerProcess
    {
        /// <summary>
        /// Runs <paramref name="fileName"/> with <paramref name="arguments"/>, each passed as one argument, and waits up
        /// to <paramref name="timeoutSeconds"/> for it to exit.
        /// </summary>
        /// <exception cref="ArgumentException">An argument contains a double quote, which cannot be passed whole.</exception>
        /// <exception cref="WorkerTimeoutException">The process was still running at the timeout; it is killed.</exception>
        public static WorkerProcessResult Run(string fileName, IReadOnlyList<string> arguments, int timeoutSeconds)
        {
            string quote = arguments.FirstOrDefault(argument => argument.Contains("\""));
            if (quote != null)
            {
                throw new ArgumentException("An argument contains a double quote: " + quote);
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = string.Join(" ", arguments.Select(argument => "\"" + argument + "\"")),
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
            if (!process.WaitForExit(timeoutSeconds * 1000))
            {
                process.Kill();
                process.WaitForExit();
                throw new WorkerTimeoutException(fileName + " did not exit within " + timeoutSeconds + " seconds.");
            }

            process.WaitForExit();
            return new WorkerProcessResult(process.ExitCode, standardOutput.Result, standardError.Result);
        }
    }
}
