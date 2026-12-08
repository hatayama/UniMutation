using System;
using System.Globalization;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Reads the <c>/proc/PID/status</c> of Linux.
    /// </summary>
    internal static class ProcStatus
    {
        /// <summary>
        /// The text for a process, or "" when it has ended or may not be read.
        /// </summary>
        public static string ReadOrEmpty(int processId)
        {
            try
            {
                return File.ReadAllText("/proc/" + processId.ToString(CultureInfo.InvariantCulture) + "/status");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }
    }
}
