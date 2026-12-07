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
    }
}
