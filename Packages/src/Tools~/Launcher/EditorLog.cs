using System;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The logs the Editors of a run write into its output folder: where each launch's log is, and the reason an Editor
    /// gave when it stopped the run.
    /// </summary>
    internal static class EditorLog
    {
        /// <summary>
        /// The start of the one line the Editor logs when it stops a run or a dry run; the reason follows it.
        /// </summary>
        public const string FatalPrefix = "[UniMutation] fatal: ";

        /// <summary>
        /// The log of the Editor the watchdog launched as attempt <paramref name="attempt"/> (from 1).
        /// </summary>
        public static string AttemptPath(string outputDirectory, int attempt)
        {
            return Path.Combine(outputDirectory, "unity-attempt" + attempt + ".log");
        }

        /// <summary>
        /// The log of the last Editor the watchdog launched into <paramref name="outputDirectory"/>, or empty when it
        /// launched none.
        /// </summary>
        public static string LastAttemptPath(string outputDirectory)
        {
            int attempt = 0;
            while (File.Exists(AttemptPath(outputDirectory, attempt + 1)))
            {
                attempt++;
            }

            return attempt == 0 ? "" : AttemptPath(outputDirectory, attempt);
        }

        /// <summary>
        /// The reason on the last fatal line of the log at <paramref name="logPath"/>, or empty when there is no such
        /// line or the log cannot be read. The stack trace Unity writes after the line is left out.
        /// </summary>
        public static string FatalReason(string logPath)
        {
            if (logPath == "" || !File.Exists(logPath))
            {
                return "";
            }

            string reason = "";
            try
            {
                // The Editor has exited, but on Windows a process it left behind can still hold the log open.
                using FileStream stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader reader = new StreamReader(stream);
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith(FatalPrefix, StringComparison.Ordinal))
                    {
                        reason = line.Substring(FatalPrefix.Length).Trim();
                    }
                }
            }
            catch (IOException)
            {
                return "";
            }
            catch (UnauthorizedAccessException)
            {
                return "";
            }

            return reason;
        }
    }
}
