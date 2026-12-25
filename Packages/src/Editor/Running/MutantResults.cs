using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Makes one result per mutant, also for one that a search for useless tests runs in several parts, each with another test.
    /// </summary>
    internal static class MutantResults
    {
        /// <summary>
        /// One result for every mutant in <paramref name="results"/>, in the order of the first one of each. They stay as they are.
        /// </summary>
        public static MutantResultData[] Join(IEnumerable<MutantResultData> results)
        {
            return results.GroupBy(result => result.id).Select(parts => LastOfEachTest(parts).Aggregate(JoinTwo)).ToArray();
        }

        /// <summary>
        /// Whether the tests of the result ran to their end, also when they failed. A test that a setup stopped did not.
        /// </summary>
        public static bool HasRun(MutantResultData result)
        {
            return RunnerOutcome.IsComplete(result.outcome) && result.stoppedBySetUp == 0;
        }

        // A search has a test that failed for what another mutant can have caused run with the mutant once more.
        private static IEnumerable<MutantResultData> LastOfEachTest(IEnumerable<MutantResultData> parts)
        {
            return parts.GroupBy(part => part.lastStartedTest).SelectMany(times => times.Key == "" ? times : LastOf(times.ToArray()));
        }

        // The last time that the test ran counts. One that had to be stopped stays too, because it says what the mutant does.
        private static IEnumerable<MutantResultData> LastOf(MutantResultData[] times)
        {
            MutantResultData last = times.LastOrDefault(HasRun) ?? times.LastOrDefault(time => RunnerOutcome.IsComplete(time.outcome));
            return times.Where(time => time == last || !RunnerOutcome.IsComplete(time.outcome));
        }

        private static MutantResultData JoinTwo(MutantResultData earlier, MutantResultData later)
        {
            // A mutant that one part detected is detected, whatever happens to the others. Only an outcome of a finished run credits all
            // the tests that failed, so it also comes before one of a part that had to be stopped.
            bool isDetectedLater = RunnerOutcome.IsComplete(later.outcome) && later.outcome != RunnerOutcome.Survived;
            bool laterDecides = earlier.outcome == RunnerOutcome.Survived || (isDetectedLater && !RunnerOutcome.IsComplete(earlier.outcome));
            MutantResultData deciding = laterDecides ? later : earlier;
            return new MutantResultData
            {
                id = earlier.id,
                outcome = deciding.outcome,
                failedTests = DetectingTests.Of(earlier).Union(DetectingTests.Of(later)).ToArray(),
                failedByCheck = DetectingTests.ByCheck(earlier).Union(DetectingTests.ByCheck(later)).ToArray(),
                stoppedBySetUp = earlier.stoppedBySetUp + later.stoppedBySetUp,
                lastStartedTest = deciding.lastStartedTest,
                total = Math.Max(0, earlier.total) + Math.Max(0, later.total),
                passed = Math.Max(0, earlier.passed) + Math.Max(0, later.passed),
                durationMs = earlier.durationMs + later.durationMs,
                guardKind = deciding.guardKind,
                detail = deciding.detail,
            };
        }
    }
}
