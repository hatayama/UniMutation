using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class MutantResultsTests
    {
        /// <summary>
        /// The results of different mutants stay apart.
        /// </summary>
        [Test]
        public void Add_OtherMutant_AddsAResult()
        {
            List<MutantResultData> results = new List<MutantResultData> { Result(1, RunnerOutcome.Killed, "A") };

            MutantResults.Add(results, Result(2, RunnerOutcome.Survived));

            Assert.That(results.Select(result => result.id), Is.EqualTo(new[] { 1, 2 }));
        }

        /// <summary>
        /// A mutant that ran in parts has one result, as the reports expect, which says that it was detected if any part did
        /// and names the tests of all parts.
        /// </summary>
        [TestCase(RunnerOutcome.Survived, "", RunnerOutcome.Survived, "", RunnerOutcome.Survived, "")]
        [TestCase(RunnerOutcome.Survived, "", RunnerOutcome.Killed, "B", RunnerOutcome.Killed, "B")]
        [TestCase(RunnerOutcome.Killed, "A", RunnerOutcome.Survived, "", RunnerOutcome.Killed, "A")]
        [TestCase(RunnerOutcome.Killed, "A", RunnerOutcome.Killed, "B", RunnerOutcome.Killed, "A,B")]
        [TestCase(RunnerOutcome.TimeoutGuard, "A", RunnerOutcome.Killed, "B", RunnerOutcome.TimeoutGuard, "A,B")]
        [TestCase(RunnerOutcome.Killed, "A", RunnerOutcome.Crash, "", RunnerOutcome.Killed, "A")]
        [TestCase(RunnerOutcome.Survived, "", RunnerOutcome.Crash, "", RunnerOutcome.Crash, "")]
        [TestCase(RunnerOutcome.RuntimeError, "", RunnerOutcome.Survived, "", RunnerOutcome.RuntimeError, "")]
        [TestCase(RunnerOutcome.RuntimeError, "", RunnerOutcome.Killed, "B", RunnerOutcome.Killed, "B")]
        public void Add_SameMutant_JoinsTheParts(string first, string firstFailed, string second, string secondFailed, string outcome, string failed)
        {
            List<MutantResultData> results = new List<MutantResultData> { Result(1, first, Split(firstFailed)) };

            MutantResults.Add(results, Result(1, second, Split(secondFailed)));

            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].outcome, Is.EqualTo(outcome));
            Assert.That(results[0].failedTests, Is.EqualTo(Split(failed)));
        }

        /// <summary>
        /// A test whose check failed in one part stays apart from those that failed for another reason.
        /// </summary>
        [Test]
        public void Add_SameMutant_JoinsTheFailedChecks()
        {
            MutantResultData first = Result(1, RunnerOutcome.Killed, "A", "B");
            first.failedByCheck = new[] { "A" };
            MutantResultData second = Result(1, RunnerOutcome.Killed, "C", "D");
            second.failedByCheck = new[] { "D" };
            List<MutantResultData> results = new List<MutantResultData> { first };

            MutantResults.Add(results, second);

            Assert.That(results[0].failedTests, Is.EqualTo(new[] { "A", "B", "C", "D" }));
            Assert.That(results[0].failedByCheck, Is.EqualTo(new[] { "A", "D" }));
        }

        /// <summary>
        /// The test that a timeout stopped detected the mutant, and stays credited when another part had been detected.
        /// </summary>
        [Test]
        public void Add_TimeoutAfterKilled_KeepsTheStoppedTest()
        {
            List<MutantResultData> results = new List<MutantResultData> { Result(1, RunnerOutcome.Killed, "A") };
            MutantResultData timeout = Result(1, RunnerOutcome.TimeoutWatchdog);
            timeout.lastStartedTest = "B";

            MutantResults.Add(results, timeout);

            Assert.That(DetectingTests.Of(results[0]), Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary>
        /// The other way round, a test that detected the mutant is credited although another part had been stopped before.
        /// </summary>
        [Test]
        public void Add_KilledAfterTimeout_CreditsBothTests()
        {
            MutantResultData timeout = Result(1, RunnerOutcome.TimeoutWatchdog);
            timeout.lastStartedTest = "A";
            List<MutantResultData> results = new List<MutantResultData> { timeout };

            MutantResults.Add(results, Result(1, RunnerOutcome.Killed, "B"));

            Assert.That(DetectingTests.Of(results[0]), Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary>
        /// A mutant that only made setups fail was still detected when the tests of the next part pass.
        /// </summary>
        [Test]
        public void Add_SurvivedAfterFailedSetup_StaysKilled()
        {
            MutantResultData stopped = Result(1, RunnerOutcome.Killed);
            stopped.stoppedBySetUp = 3;
            List<MutantResultData> results = new List<MutantResultData> { stopped };

            MutantResults.Add(results, Result(1, RunnerOutcome.Survived));

            Assert.That(results[0].outcome, Is.EqualTo(RunnerOutcome.Killed));
            Assert.That(results[0].failedTests, Is.Empty);
            Assert.That(results[0].stoppedBySetUp, Is.EqualTo(3));
        }

        /// <summary>
        /// The numbers of the parts add up, and a part that did not finish, which has none, does not spoil them.
        /// </summary>
        [Test]
        public void Add_SameMutant_AddsTheNumbers()
        {
            List<MutantResultData> results = new List<MutantResultData> { Result(1, RunnerOutcome.Survived) };

            MutantResults.Add(results, Result(1, RunnerOutcome.Survived));
            MutantResults.Add(results, new MutantResultData { id = 1, outcome = RunnerOutcome.Crash });

            Assert.That(new[] { results[0].total, results[0].passed, results[0].durationMs }, Is.EqualTo(new long[] { 6, 4, 20 }));
        }

        private static string[] Split(string names)
        {
            return names.Split(',').Where(name => name.Length > 0).ToArray();
        }

        private static MutantResultData Result(int id, string outcome, params string[] failed)
        {
            return new MutantResultData { id = id, outcome = outcome, failedTests = failed, total = 3, passed = 2, durationMs = 10 };
        }
    }
}
