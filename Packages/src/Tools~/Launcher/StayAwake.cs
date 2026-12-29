using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Keeps macOS and Windows from going to sleep by themselves because nobody uses the computer. A run takes long, and nothing of it goes
    /// on in a sleep. Closing a laptop still sends it to sleep.
    /// </summary>
    internal sealed class StayAwake : IDisposable
    {
        // ES_CONTINUOUS and ES_SYSTEM_REQUIRED of <winbase.h>.
        private const uint UntilTheNextCall = 0x80000000;
        private const uint SystemRequired = 1;

        private readonly Process? caffeinate;

        private StayAwake(Process? caffeinate)
        {
            this.caffeinate = caffeinate;
        }

        /// <summary>
        /// Starts it. The same thread has to dispose of the result, because Windows keeps this for each thread. It also ends with the
        /// launcher, however that ends.
        /// </summary>
        public static StayAwake Begin()
        {
            if (OperatingSystem.IsWindows())
            {
                SetThreadExecutionState(UntilTheNextCall | SystemRequired);
            }

            return new StayAwake(OperatingSystem.IsMacOS() ? CaffeinateOrNull() : null);
        }

        /// <summary>
        /// Lets the computer sleep again.
        /// </summary>
        public void Dispose()
        {
            if (OperatingSystem.IsWindows())
            {
                SetThreadExecutionState(UntilTheNextCall);
            }

            if (caffeinate != null)
            {
                caffeinate.Kill();
                caffeinate.WaitForExit();
                caffeinate.Dispose();
            }
        }

        private static Process? CaffeinateOrNull()
        {
            // Without its own streams it would hold those of the launcher open, and who reads them would wait for it.
            ProcessStartInfo startInfo = new ProcessStartInfo("/usr/bin/caffeinate")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add("-w");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
            try
            {
                return Process.Start(startInfo);
            }
            catch (Win32Exception)
            {
                // A run gets over a sleep, so this is no reason to stop it.
                return null;
            }
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}
