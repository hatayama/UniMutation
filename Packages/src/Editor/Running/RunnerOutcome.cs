namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The outcomes the runner records for a mutant, by the names the worker's report reads.
    /// </summary>
    internal static class RunnerOutcome
    {
        public const string Killed = "Killed";
        public const string Survived = "Survived";

        /// <summary>The mutant was not run, because no test runs its code.</summary>
        public const string NoCoverage = "NoCoverage";

        /// <summary>
        /// The tests that run the mutated code without mutants passed, but did not come to it again with the mutant on, or would not have.
        /// It runs once in each Editor and its result is kept, such as a method that a static field is set from. So nothing is known
        /// about the mutant.
        /// </summary>
        public const string RunsOnce = "RunsOnce";

        /// <summary>A guard stopped a loop, recursion or call in the mutated code past its deadline, or a wait on the main thread.</summary>
        public const string TimeoutGuard = "TimeoutGuard";

        /// <summary>
        /// The runner cancelled the tests because they ran past the run deadline, or because one that had run past the deadline of a guard
        /// filled the log.
        /// </summary>
        public const string TimeoutRunDeadline = "TimeoutRunDeadline";

        /// <summary>The watchdog killed an Editor that stopped writing its heartbeat.</summary>
        public const string TimeoutWatchdog = "TimeoutWatchdog";

        /// <summary>A test wrote more log messages than the limit.</summary>
        public const string LogFlood = "LogFlood";

        /// <summary>The watchdog killed an Editor that used more memory than the limit.</summary>
        public const string MemoryLimit = "MemoryLimit";

        /// <summary>The Editor ended without finishing the tests, for example with a segmentation fault.</summary>
        public const string Crash = "Crash";

        /// <summary>The tests finished but cannot be compared with the baseline, for example because fewer ran.</summary>
        public const string RuntimeError = "RuntimeError";

        /// <summary>
        /// Whether every test of the run got a result that says something about the mutant.
        /// </summary>
        public static bool IsComplete(string outcome)
        {
            return outcome == Survived || outcome == Killed || outcome == TimeoutGuard;
        }
    }
}
