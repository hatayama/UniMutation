using System;
using System.Collections.Generic;

namespace UniMutation.Launcher
{
    /// <summary>
    /// What the watchdog launches and the limits it kills the Editor by.
    /// </summary>
    internal sealed class WatchdogSettings
    {
        public WatchdogSettings(
            string unity,
            string projectRoot,
            string outputDirectory,
            int staleSeconds,
            int graceSeconds,
            int memoryLimitMb,
            bool stopAfterPrepare,
            IReadOnlyList<string> unityArguments)
        {
            // A limit below one second or one MB would kill every Editor at its first poll.
            if (staleSeconds < 1 || graceSeconds < 1 || memoryLimitMb < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(staleSeconds), "the watchdog's limits must be at least 1");
            }

            Unity = unity;
            ProjectRoot = projectRoot;
            OutputDirectory = outputDirectory;
            StaleSeconds = staleSeconds;
            GraceSeconds = graceSeconds;
            MemoryLimitMb = memoryLimitMb;
            StopAfterPrepare = stopAfterPrepare;
            UnityArguments = unityArguments;
        }

        /// <summary>
        /// The Unity Editor binary.
        /// </summary>
        public string Unity { get; }

        public string ProjectRoot { get; }

        /// <summary>
        /// Where the watchdog writes its log and the Editor logs of each attempt.
        /// </summary>
        public string OutputDirectory { get; }

        /// <summary>
        /// How old the runner's heartbeat may get before the Editor counts as frozen, unless the runner has asked for more time.
        /// </summary>
        public int StaleSeconds { get; }

        /// <summary>
        /// How long a launched Editor may take to write its first heartbeat.
        /// </summary>
        public int GraceSeconds { get; }

        public int MemoryLimitMb { get; }

        /// <summary>
        /// Whether to stop once the preparing launch has put the mutated sources in place.
        /// </summary>
        public bool StopAfterPrepare { get; }

        /// <summary>
        /// The Editor's arguments; the watchdog adds -logFile for each attempt.
        /// </summary>
        public IReadOnlyList<string> UnityArguments { get; }
    }
}
