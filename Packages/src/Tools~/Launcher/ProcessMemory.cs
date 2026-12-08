using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Reads how much memory processes take from the machine, including what the system has compressed or swapped out.
    /// </summary>
    internal static class ProcessMemory
    {
        private const long BytesPerMb = 1024 * 1024;

        // rusage_info_v0 of <sys/resource.h>: a UUID of 16 bytes and ten 64-bit numbers, of which ri_phys_footprint is the eighth.
        private const int UsageInfoVersion = 0;
        private const int UsageInfoLength = 12;
        private const int FootprintIndex = 9;

        /// <summary>
        /// The memory in MB of the process together with every process it started, or 0 once it has ended.
        /// </summary>
        public static long FamilyMb(Process process)
        {
            // Code under test can start processes without end while the Editor itself stays small.
            return process.HasExited ? 0 : ProcessFamily.IdsOf(process.Id).Sum(UsedBytes) / BytesPerMb;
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

        // Not the resident memory: it shrinks when memory runs short, so the bigger the trouble, the smaller a leaking process looks.
        private static long UsedBytes(int processId)
        {
            if (OperatingSystem.IsWindows())
            {
                return PrivateBytes(processId);
            }

            if (OperatingSystem.IsMacOS())
            {
                ulong[] info = new ulong[UsageInfoLength];
                // It fails for a process that has ended since it was listed.
                return proc_pid_rusage(processId, UsageInfoVersion, info) == 0 ? (long)info[FootprintIndex] : 0;
            }

            return BytesInStatus(ProcStatus.ReadOrEmpty(processId));
        }

        private static long PrivateBytes(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return process.PrivateMemorySize64;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // It has ended since it was listed.
                return 0;
            }
        }

        [DllImport("/usr/lib/libproc.dylib")]
        private static extern int proc_pid_rusage(int pid, int flavor, [Out] ulong[] buffer);
    }
}
