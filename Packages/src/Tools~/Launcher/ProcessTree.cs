using System;
using System.ComponentModel;
using System.Diagnostics;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Stops the Editor together with every process it started.
    /// </summary>
    internal static class ProcessTree
    {
        /// <summary>
        /// Kills the process and its descendants and waits for it to end. The worker runs as the Editor's child, and one
        /// left running would go on writing mutated sources into the project after the watchdog has restored it.
        /// </summary>
        public static void Kill(Process process)
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
                // It ended before the kill.
            }
            catch (Win32Exception)
            {
                // It ended while its tree was being walked.
            }

            process.WaitForExit(30000);
        }
    }
}
