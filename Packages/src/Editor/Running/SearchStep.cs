namespace UniMutation.Editor.Running
{
    /// <summary>
    /// One mutant to run in a search for useless tests, and the tests to run against it.
    /// </summary>
    internal sealed class SearchStep
    {
        public SearchStep(int position, TestSelection selection)
        {
            Position = position;
            Selection = selection;
        }

        /// <summary>Position of the mutant in the plan.</summary>
        public int Position { get; }

        public TestSelection Selection { get; }
    }
}
