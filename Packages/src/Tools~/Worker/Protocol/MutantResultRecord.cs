using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// How the tests went against one mutant.
    /// </summary>
    internal sealed class MutantResultRecord
    {
        public int Id { get; set; }

        /// <summary>
        /// One of Killed, Survived, NoCoverage, RunsOnce, TimeoutGuard, TimeoutRunDeadline, TimeoutWatchdog, LogFlood, MemoryLimit,
        /// Crash, RuntimeError.
        /// </summary>
        public string Outcome { get; set; } = "";

        /// <summary>Full names of the tests that ran and failed.</summary>
        public string[] FailedTests { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Those of <see cref="FailedTests"/> that found something wrong themselves. The others failed because the target threw an
        /// exception or logged an error.
        /// </summary>
        public string[] FailedByCheck { get; set; } = Array.Empty<string>();

        /// <summary>Number of tests that failed without running, because a setup failed. They did not detect the mutant.</summary>
        public int StoppedBySetUp { get; set; }

        /// <summary>Full name of the last test that started; empty when unknown.</summary>
        public string LastStartedTest { get; set; } = "";

        /// <summary>Number of tests that ran; -1 when unknown.</summary>
        public int Total { get; set; } = -1;

        /// <summary>Number of tests that passed; -1 when unknown.</summary>
        public int Passed { get; set; } = -1;

        public long DurationMs { get; set; }

        /// <summary>"Loop", "Entry", "Stack", "Wait", or empty when no guard fired.</summary>
        public string GuardKind { get; set; } = "";

        public string Detail { get; set; } = "";
    }
}
