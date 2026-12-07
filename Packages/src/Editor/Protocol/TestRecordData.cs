using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// One test that ran in the baseline. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class TestRecordData
    {
        public string fullName = "";

        /// <summary>Full name of the class that holds the test, or "(unknown)".</summary>
        public string fixture = "";

        /// <summary>
        /// Whether the test failed without mutants, in any launch of the Editor. It did not run against the mutants of that
        /// launch.
        /// </summary>
        public bool failedWithoutMutants;

        /// <summary>Number of mutants to run whose code the test runs. Set when the session ends.</summary>
        public int reached;

        /// <summary>
        /// Number of those that the test ran against, in runs in which every test got a result. A test that never failed passed
        /// with all of them.
        /// </summary>
        public int tried;
    }
}
