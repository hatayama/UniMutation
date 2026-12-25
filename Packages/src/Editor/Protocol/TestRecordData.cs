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

        /// <summary>Name of the test method, which its cases share, or "" when it is not known.</summary>
        public string method = "";

        /// <summary>
        /// Whether the test failed without mutants, in any launch of the Editor. It did not run against the mutants of that
        /// launch.
        /// </summary>
        public bool failedWithoutMutants;

        /// <summary>
        /// Number of mutants to run whose code the test runs. In a search for useless tests, without the setups that several
        /// fixtures share.
        /// </summary>
        public int reached;

        /// <summary>
        /// Number of those that the test ran against, in runs in which every test got a result. A test that never failed passed
        /// with all of them.
        /// </summary>
        public int tried;

        /// <summary>
        /// Whether the code of the test or of a setup loads an asset. The test may check that, and no mutant changes an asset.
        /// </summary>
        public bool loadsAsset;

        /// <summary>
        /// Name of the assembly that uses a target and that the code of the test and its setups calls more than any target, or "" when there
        /// is none. The test may be about that assembly, and run code of the targets only by way of it.
        /// </summary>
        public string mostCalled = "";

        /// <summary>
        /// Takes in how many mutants the test reaches in this launch of the Editor.
        /// </summary>
        public void TakeReached(int mutants)
        {
            // Fewer than the test has met when another test has been the first here to need code that runs only once.
            reached = Math.Max(mutants, tried);
        }

        /// <summary>
        /// Takes in that the test ran against one more mutant.
        /// </summary>
        public void TakeTried()
        {
            tried += 1;
            // Those that it meets in two launches can be others, and together more than it reaches in either.
            reached = Math.Max(reached, tried);
        }
    }
}
