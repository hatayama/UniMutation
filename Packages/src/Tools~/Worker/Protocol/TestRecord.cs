namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// One test the run knows about.
    /// </summary>
    internal sealed class TestRecord
    {
        public string FullName { get; set; } = "";

        /// <summary>Full name of the test class.</summary>
        public string Fixture { get; set; } = "";

        /// <summary>Name of the test method, which its cases share, or "" when it is not known.</summary>
        public string Method { get; set; } = "";

        /// <summary>
        /// Whether the test failed without mutants, in any launch of the Editor. It did not run against the mutants of that
        /// launch.
        /// </summary>
        public bool FailedWithoutMutants { get; set; }

        /// <summary>Number of mutants to run whose code the test runs.</summary>
        public int Reached { get; set; }

        /// <summary>
        /// Number of those that the test ran against, in runs in which every test got a result. A test that never failed passed
        /// with all of them.
        /// </summary>
        public int Tried { get; set; }

        /// <summary>
        /// Whether the code of the test or of a setup loads an asset. The test may check that, and no mutant changes an asset.
        /// </summary>
        public bool LoadsAsset { get; set; }

        /// <summary>
        /// Name of the assembly that uses a target and that the code of the test and its setups calls more than any target, or "" when there
        /// is none. The test may be about that assembly, and run code of the targets only by way of it.
        /// </summary>
        public string MostCalled { get; set; } = "";
    }
}
