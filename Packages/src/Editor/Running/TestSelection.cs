namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The tests to run against one mutant.
    /// </summary>
    internal sealed class TestSelection
    {
        /// <param name="names">Full names of the tests, once each.</param>
        /// <param name="count">How many tests have these names.</param>
        public TestSelection(string[] names, int count)
        {
            Names = names;
            Count = count;
        }

        /// <summary>Full names of the tests to run, once each.</summary>
        public string[] Names { get; }

        /// <summary>
        /// Number of tests that have to run: 0 when no test can detect the mutant, and more than the names when tests share
        /// one.
        /// </summary>
        public int Count { get; }
    }
}
