using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells which tests detected a mutant. It has to agree with the worker, which credits the tests in the reports: a test
    /// that a search stops using but the report does not credit would be listed as useless.
    /// </summary>
    internal static class DetectingTests
    {
        /// <summary>
        /// Full names of the tests that detected the mutant of <paramref name="result"/>; none when the outcome does not say.
        /// </summary>
        public static IReadOnlyCollection<string> Of(MutantResultData result)
        {
            switch (result.outcome)
            {
                case RunnerOutcome.Killed:
                    return result.failedTests;
                case RunnerOutcome.TimeoutGuard:
                    return result.failedTests.Length > 0 || result.stoppedBySetUp > 0 ? result.failedTests : LastStarted(result);
                case RunnerOutcome.TimeoutRunDeadline:
                    return result.failedTests.Union(LastStarted(result)).ToArray();
                case RunnerOutcome.TimeoutWatchdog:
                    return LastStarted(result);
                default:
                    return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Full names of the tests that detected the mutant of <paramref name="result"/> by a check of their own. A test that a
        /// timeout stopped did not get to its check.
        /// </summary>
        public static IReadOnlyCollection<string> ByCheck(MutantResultData result)
        {
            return Of(result).Intersect(result.failedByCheck).ToArray();
        }

        private static string[] LastStarted(MutantResultData result)
        {
            return result.lastStartedTest.Length > 0 ? new[] { result.lastStartedTest } : Array.Empty<string>();
        }
    }
}
