namespace UniMutation.Editor.Session
{
    /// <summary>
    /// The exit codes the Editor ends with; the watchdog decides from them whether to relaunch.
    /// </summary>
    internal static class RunnerExitCodes
    {
        /// <summary>The dry run or the session finished.</summary>
        public const int Success = 0;

        /// <summary>The session cannot go on; the project's files were put back if that was possible.</summary>
        public const int Fatal = 4;

        /// <summary>The mutated sources are in place; the Editor has to be relaunched to compile them.</summary>
        public const int Prepared = 5;

        /// <summary>A mutant left the Editor in a state that fails tests or the test framework; a new one has to go on.</summary>
        public const int Relaunch = 8;
    }
}
