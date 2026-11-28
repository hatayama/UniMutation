using System.Collections.Generic;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// A watchdog the shared cases run against, so the shell watchdog and the C# one are held to the same cases.
    /// </summary>
    internal interface IWatchdogUnderTest
    {
        /// <summary>
        /// Watches the Editor until the session ends and returns the watchdog's exit code. The environment is added to
        /// the processes the watchdog starts.
        /// </summary>
        int Run(
            string unity,
            string project,
            string output,
            int staleSeconds,
            int graceSeconds,
            int memoryLimitMb,
            bool stopAfterPrepare,
            IReadOnlyList<string> unityArguments,
            IReadOnlyDictionary<string, string> environment);
    }
}
