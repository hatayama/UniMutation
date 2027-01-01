namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Decides the outcome of a mutant from how its test run finished.
    /// </summary>
    internal static class OutcomeClassifier
    {
        /// <summary>
        /// Classifies a run that reported its results.
        /// </summary>
        /// <param name="logFloodTripped">A test wrote more log messages than the limit.</param>
        /// <param name="guardFired">A guard in the mutated code fired during the run.</param>
        /// <param name="guardKind">The kind of the first guard that fired, or null when none fired.</param>
        /// <param name="total">Number of tests that ran.</param>
        /// <param name="expectedTotal">Number of tests that were to run.</param>
        /// <param name="failedCount">Number of tests that failed.</param>
        /// <param name="hasMutantRun">Whether the run came to the mutated code.</param>
        public static OutcomeClassification Classify(
            bool logFloodTripped, bool guardFired, string guardKind, int total, int expectedTotal, int failedCount, bool hasMutantRun)
        {
            // The runner fires a guard itself to stop a flooding test, so the flood is the cause, not the guard.
            if (logFloodTripped)
            {
                return new OutcomeClassification(RunnerOutcome.LogFlood, "", "");
            }

            if (guardFired)
            {
                return new OutcomeClassification(RunnerOutcome.TimeoutGuard, guardKind ?? "", "");
            }

            // Checked before the failures so that a run in which no test ran is never taken for a survivor.
            if (total != expectedTotal)
            {
                return new OutcomeClassification(RunnerOutcome.RuntimeError, "", "test count " + total + " != expected " + expectedTotal);
            }

            if (failedCount > 0)
            {
                return new OutcomeClassification(RunnerOutcome.Killed, "", "");
            }

            // After the failures, because one of them can have kept the tests from the mutated code.
            return new OutcomeClassification(hasMutantRun ? RunnerOutcome.Survived : RunnerOutcome.RunsOnce, "", "");
        }
    }
}
