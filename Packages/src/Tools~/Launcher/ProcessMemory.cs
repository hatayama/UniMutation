using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Reads how much memory a process takes from the machine, including what the system has compressed or swapped out.
    /// </summary>
    internal static class ProcessMemory
    {
        private const long BytesPerMb = 1024 * 1024;

        // rusage_info_v0 of <sys/resource.h>: a UUID of 16 bytes and ten 64-bit numbers, of which ri_phys_footprint is the eighth.
        private const int UsageInfoVersion = 0;
        private const int UsageInfoLength = 12;
        private const int FootprintIndex = 9;

        /// <summary>
        /// The process's memory in MB, or 0 once it has ended.
        /// </summary>
        public static long UsedMb(Process process)
        {
            try
            {
                process.Refresh();
                // The resident set alone shrinks when memory runs short, so the bigger the trouble, the smaller a leaking Editor looks.
                return UsedBytes(process) / BytesPerMb;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }

        /// <summary>
        /// The resident and the swapped-out bytes in the text of a Linux <c>/proc/PID/status</c>. A process that is ending has neither.
        /// </summary>
        internal static long BytesInStatus(string status)
        {
            long kilobytes = 0;
            foreach (string line in status.Split('\n'))
            {
                if (line.StartsWith("VmRSS:", StringComparison.Ordinal) || line.StartsWith("VmSwap:", StringComparison.Ordinal))
                {
                    string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    kilobytes += long.Parse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture);
                }
            }

            return kilobytes * 1024;
        }

        private static long UsedBytes(Process process)
        {
            if (OperatingSystem.IsWindows())
            {
                return process.PrivateMemorySize64;
            }

            if (OperatingSystem.IsMacOS())
            {
                ulong[] info = new ulong[UsageInfoLength];
                // It only fails for a process that has ended, since the Editor belongs to the same user.
                return proc_pid_rusage(process.Id, UsageInfoVersion, info) == 0 ? (long)info[FootprintIndex] : 0;
            }

            try
            {
                return BytesInStatus(File.ReadAllText("/proc/" + process.Id.ToString(CultureInfo.InvariantCulture) + "/status"));
            }
            catch (IOException)
            {
                // The folder goes away with the process.
                return 0;
            }
        }

        [DllImport("/usr/lib/libproc.dylib")]
        private static extern int proc_pid_rusage(int pid, int flavor, [Out] ulong[] buffer);
    }
}
