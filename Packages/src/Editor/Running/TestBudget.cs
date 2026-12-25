namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The time that the tests of a mutant may take together. What runs between two tests, such as a one-time setup, takes none of it.
    /// </summary>
    /// <remarks>All times are seconds, and each method is told the time now.</remarks>
    internal sealed class TestBudget
    {
        private double left;
        private double startedAt;
        private bool isTestRunning;

        /// <param name="seconds">How long the tests may take together.</param>
        public TestBudget(double seconds)
        {
            left = seconds;
        }

        /// <summary>Whether the tests so far have left no time for another one.</summary>
        public bool IsUsedUp => left <= 0;

        /// <summary>
        /// Returns when the test that starts now has used up the time.
        /// </summary>
        public double TestStarted(double now)
        {
            startedAt = now;
            isTestRunning = true;
            return now + left;
        }

        /// <summary>
        /// Takes off the time of the test that ends now.
        /// </summary>
        public void TestFinished(double now)
        {
            // The framework also reports the tests that a failed setup has skipped, and it never started them.
            if (!isTestRunning)
            {
                return;
            }

            left -= now - startedAt;
            isTestRunning = false;
        }
    }
}
