using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Collects how the tests of a round end, and makes a result of its own for each of them.
    /// </summary>
    internal sealed class RoundResults
    {
        private readonly SearchRound round;
        private readonly FailureSource source;
        private readonly Func<string, bool> hasMutantRun;

        // In the order in which the tests ended first.
        private readonly List<EndedTest> ended = new List<EndedTest>();
        private readonly Dictionary<string, EndedTest> endedByName = new Dictionary<string, EndedTest>();

        /// <param name="round">The round.</param>
        /// <param name="source">Tells the failed checks of the tests from other failures.</param>
        /// <param name="hasMutantRun">Whether the test with a full name came to the code of its mutant. It is asked when the results are.</param>
        public RoundResults(SearchRound round, FailureSource source, Func<string, bool> hasMutantRun)
        {
            this.round = round;
            this.source = source;
            this.hasMutantRun = hasMutantRun;
        }

        /// <summary>
        /// Takes in how a test ended. The framework can report one that it repeats after each time, and the last report counts.
        /// A test that is not in the round is left out.
        /// </summary>
        public void Take(TestReport report)
        {
            EndedTest test = EndedOrNull(report.FullName);
            if (test != null)
            {
                test.Reports[report.Id] = report;
            }
        }

        /// <summary>
        /// Takes in that a guard in the mutated code stopped the test.
        /// </summary>
        public void TakeGuard(string testName, string guardKind)
        {
            EndedTest test = EndedOrNull(testName);
            if (test != null)
            {
                test.HasGuardFired = true;
                test.GuardKind = guardKind;
            }
        }

        /// <summary>
        /// Takes in that the test wrote more log messages than the limit, which <paramref name="detail"/> tells.
        /// </summary>
        public void TakeLogFlood(string testName, string detail)
        {
            EndedTest test = EndedOrNull(testName);
            if (test != null)
            {
                test.HasFlooded = true;
                test.FloodDetail = detail;
            }
        }

        /// <summary>
        /// The results so far by the full name of the test, each with the mutant that the test has in the round.
        /// </summary>
        public IReadOnlyList<(string Test, MutantResultData Result)> ToList()
        {
            return ended.Select(test => (test.Name, ResultOf(test))).ToList();
        }

        private EndedTest EndedOrNull(string testName)
        {
            if (!round.Has(testName))
            {
                return null;
            }

            if (!endedByName.TryGetValue(testName, out EndedTest test))
            {
                test = new EndedTest(testName);
                endedByName.Add(testName, test);
                ended.Add(test);
            }

            return test;
        }

        private MutantResultData ResultOf(EndedTest test)
        {
            RunFailures failures = new RunFailures(source);
            foreach (TestReport report in test.Reports.Values.Where(report => report.HasFailed))
            {
                failures.Add(report.FullName, report.ResultState, report.Message, report.StackTrace);
            }

            int total = test.Reports.Count;
            OutcomeClassification classification = OutcomeClassifier.Classify(
                test.HasFlooded, test.HasGuardFired, test.GuardKind, total, total, failures.Count, hasMutantRun(test.Name));
            return new MutantResultData
            {
                id = round.MutantOf(test.Name),
                outcome = classification.Outcome,
                failedTests = failures.Failed,
                failedByCheck = failures.FailedByCheck,
                stoppedBySetUp = failures.Stopped.Length,
                lastStartedTest = test.Name,
                total = total,
                passed = test.Reports.Values.Count(report => report.HasPassed),
                durationMs = (long)(test.Reports.Values.Sum(report => report.Seconds) * 1000),
                guardKind = classification.GuardKind,
                detail = test.HasFlooded ? test.FloodDetail : classification.Detail,
            };
        }

        private sealed class EndedTest
        {
            public EndedTest(string name)
            {
                Name = name;
            }

            public string Name { get; }

            // By the id of the test, because several can have the same name.
            public Dictionary<string, TestReport> Reports { get; } = new Dictionary<string, TestReport>();

            public bool HasGuardFired { get; set; }

            public string GuardKind { get; set; } = "";

            public bool HasFlooded { get; set; }

            public string FloodDetail { get; set; } = "";
        }
    }
}
