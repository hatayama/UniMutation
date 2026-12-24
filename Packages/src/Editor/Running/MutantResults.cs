using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Keeps one result per mutant, also for one that a search for useless tests runs in several parts, each with another test.
    /// </summary>
    internal static class MutantResults
    {
        /// <summary>
        /// Adds <paramref name="result"/> to <paramref name="results"/>, or joins it with the one its mutant already has.
        /// </summary>
        public static void Add(List<MutantResultData> results, MutantResultData result)
        {
            MutantResultData earlier = results.Find(other => other.id == result.id);
            if (earlier == null)
            {
                results.Add(result);
                return;
            }

            string[] detecting = DetectingTests.Of(earlier).Union(DetectingTests.Of(result)).ToArray();
            string[] byCheck = DetectingTests.ByCheck(earlier).Union(DetectingTests.ByCheck(result)).ToArray();
            // A mutant that one part detected is detected, whatever happens to the others. Only an outcome of a finished run credits all
            // the tests that failed, so it also comes before one of a part that had to be stopped.
            bool isDetectedLater = RunnerOutcome.IsComplete(result.outcome) && result.outcome != RunnerOutcome.Survived;
            if (earlier.outcome == RunnerOutcome.Survived || (isDetectedLater && !RunnerOutcome.IsComplete(earlier.outcome)))
            {
                earlier.outcome = result.outcome;
                earlier.lastStartedTest = result.lastStartedTest;
                earlier.guardKind = result.guardKind;
                earlier.detail = result.detail;
            }

            earlier.failedTests = detecting;
            earlier.failedByCheck = byCheck;
            earlier.stoppedBySetUp += result.stoppedBySetUp;
            earlier.total = Math.Max(0, earlier.total) + Math.Max(0, result.total);
            earlier.passed = Math.Max(0, earlier.passed) + Math.Max(0, result.passed);
            earlier.durationMs += result.durationMs;
        }
    }
}
