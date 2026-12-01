using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Puts the project's files back with the worker's restore command when a session left them mutated.
    /// </summary>
    internal static class Restorer
    {
        /// <summary>
        /// Restores the files when the session has a manifest, writing the worker's output to the log. Returns false
        /// when the files stay mutated; the session then keeps what is needed to retry.
        /// </summary>
        public static bool RestoreIfNeeded(SessionFiles session, WatchdogLog log)
        {
            if (!File.Exists(session.ManifestPath))
            {
                return true;
            }

            if (!File.Exists(session.WorkerCommandPath))
            {
                log.Line("manifest without " + session.WorkerCommandPath + "; cannot restore");
                return false;
            }

            // Line 1 is the dotnet host, line 2 the worker; both written by the Editor that prepared the session.
            string[] lines = File.ReadAllLines(session.WorkerCommandPath);
            if (lines.Length < 2)
            {
                log.Line(session.WorkerCommandPath + " has fewer than two lines; cannot restore");
                return false;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo(lines[0])
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.ArgumentList.Add(lines[1]);
            startInfo.ArgumentList.Add("restore");
            startInfo.ArgumentList.Add(session.ManifestPath);

            int exitCode;
            try
            {
                using Process worker = new Process { StartInfo = startInfo };
                worker.OutputDataReceived += (_, line) => WriteRaw(log, line.Data);
                worker.ErrorDataReceived += (_, line) => WriteRaw(log, line.Data);
                worker.Start();
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
                worker.WaitForExit();
                exitCode = worker.ExitCode;
            }
            catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException)
            {
                log.Line("restore could not start: " + exception.Message);
                return false;
            }

            if (exitCode != 0)
            {
                log.Line("restore exited " + exitCode);
                return false;
            }

            log.Line("restored the project's files");
            return true;
        }

        private static void WriteRaw(WatchdogLog log, string? line)
        {
            if (line != null)
            {
                log.Raw(line);
            }
        }
    }
}
