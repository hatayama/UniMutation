using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// How running the tests against one mutant ended. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class MutantResultData
    {
        public int id;

        /// <summary>One of the runner outcomes, for example "Killed" or "TimeoutGuard".</summary>
        public string outcome = "";

        /// <summary>Full names of the tests that ran and failed.</summary>
        public string[] failedTests = Array.Empty<string>();

        /// <summary>
        /// Those of <see cref="failedTests"/> that found something wrong themselves. The others failed because the target threw an
        /// exception or logged an error.
        /// </summary>
        public string[] failedByCheck = Array.Empty<string>();

        /// <summary>Number of tests that failed without running, because a setup failed. They did not detect the mutant.</summary>
        public int stoppedBySetUp;

        /// <summary>Full name of the test that was running when the run stopped, or "".</summary>
        public string lastStartedTest = "";

        /// <summary>Number of tests that ran, or -1 when the run did not finish.</summary>
        public int total = -1;

        /// <summary>Number of tests that passed, or -1 when the run did not finish.</summary>
        public int passed = -1;

        public long durationMs;

        /// <summary>"Loop", "Entry", "Stack" or "Wait" when a guard stopped the mutant, otherwise "".</summary>
        public string guardKind = "";

        public string detail = "";
    }
}
