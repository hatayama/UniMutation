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
        public void Join_OtherMutants_KeepsThemApart()
        {
            MutantResultData[] results = MutantResults.Join(new[]
            {
                Result(2, RunnerOutcome.Killed, "A"), Result(1, RunnerOutcome.Survived), Result(2, RunnerOutcome.Survived),
            });

            Assert.That(results.Select(result => (result.id, result.total)), Is.EqualTo(new[] { (2, 6), (1, 3) }));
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
        public void Join_SameMutant_JoinsTheParts(string first, string firstFailed, string second, string secondFailed, string outcome, string failed)
        {
            MutantResultData joined = Join(Result(1, first, Split(firstFailed)), Result(1, second, Split(secondFailed)));

            Assert.That(joined.outcome, Is.EqualTo(outcome));
            Assert.That(joined.failedTests, Is.EqualTo(Split(failed)));
        }

        /// <summary>
        /// Of the times that a test ran with the mutant, the last one counts, because another mutant can have caused the failure before it. A
        /// time at which a setup stopped the test tells nothing, so it only counts when there is no other.
        /// </summary>
        [TestCase("failed", "passed", RunnerOutcome.Survived, "", 0)]
        [TestCase("failed", "failed", RunnerOutcome.Killed, "A", 0)]
        [TestCase("failed", "stopped", RunnerOutcome.Killed, "A", 0)]
        [TestCase("stopped", "passed", RunnerOutcome.Survived, "", 0)]
        [TestCase("stopped", "stopped", RunnerOutcome.Killed, "", 1)]
        public void Join_TestRanWithTheMutantAgain_CountsTheLastTime(string first, string second, string outcome, string failed, int stoppedBySetUp)
        {
            MutantResultData joined = Join(OfTest("A", first), OfTest("A", second), OfTest("B", "passed"));

            Assert.That(joined.outcome, Is.EqualTo(outcome));
            Assert.That(joined.failedTests, Is.EqualTo(Split(failed)));
            Assert.That(joined.stoppedBySetUp, Is.EqualTo(stoppedBySetUp));
            Assert.That(joined.total, Is.EqualTo(2));
        }

        /// <summary>
        /// A test that had to be stopped when it met the mutant again keeps both results: the mutant was detected, and it does something
        /// wrong.
        /// </summary>
        [Test]
        public void Join_TestHadToBeStoppedTheSecondTime_KeepsTheFirst()
        {
            MutantResultData crash = new MutantResultData { id = 1, outcome = RunnerOutcome.Crash, lastStartedTest = "A" };

            MutantResultData joined = Join(OfTest("A", "failed"), crash);

            Assert.That(joined.outcome, Is.EqualTo(RunnerOutcome.Killed));
            Assert.That(joined.failedTests, Is.EqualTo(new[] { "A" }));
        }

        /// <summary>
        /// A test whose check failed in one part stays apart from those that failed for another reason.
        /// </summary>
        [Test]
        public void Join_SameMutant_JoinsTheFailedChecks()
        {
            MutantResultData first = Result(1, RunnerOutcome.Killed, "A", "B");
            first.failedByCheck = new[] { "A" };
            MutantResultData second = Result(1, RunnerOutcome.Killed, "C", "D");
            second.failedByCheck = new[] { "D" };

            MutantResultData joined = Join(first, second);

            Assert.That(joined.failedTests, Is.EqualTo(new[] { "A", "B", "C", "D" }));
            Assert.That(joined.failedByCheck, Is.EqualTo(new[] { "A", "D" }));
        }

        /// <summary>
        /// The test that a timeout stopped detected the mutant, and stays credited when another part had been detected.
        /// </summary>
        [Test]
        public void Join_TimeoutAfterKilled_KeepsTheStoppedTest()
        {
            MutantResultData timeout = Result(1, RunnerOutcome.TimeoutWatchdog);
            timeout.lastStartedTest = "B";

            MutantResultData joined = Join(Result(1, RunnerOutcome.Killed, "A"), timeout);

            Assert.That(DetectingTests.Of(joined), Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary>
        /// The other way round, a test that detected the mutant is credited although another part had been stopped before.
        /// </summary>
        [Test]
        public void Join_KilledAfterTimeout_CreditsBothTests()
        {
            MutantResultData timeout = Result(1, RunnerOutcome.TimeoutWatchdog);
            timeout.lastStartedTest = "A";

            MutantResultData joined = Join(timeout, Result(1, RunnerOutcome.Killed, "B"));

            Assert.That(DetectingTests.Of(joined), Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary>
        /// A mutant that only made setups fail was still detected when the tests of the next part pass.
        /// </summary>
        [Test]
        public void Join_SurvivedAfterFailedSetup_StaysKilled()
        {
            MutantResultData stopped = Result(1, RunnerOutcome.Killed);
            stopped.stoppedBySetUp = 3;

            MutantResultData joined = Join(stopped, Result(1, RunnerOutcome.Survived));

            Assert.That(joined.outcome, Is.EqualTo(RunnerOutcome.Killed));
            Assert.That(joined.failedTests, Is.Empty);
            Assert.That(joined.stoppedBySetUp, Is.EqualTo(3));
        }

        /// <summary>
        /// The numbers of the parts add up, and a part that did not finish, which has none, does not spoil them.
        /// </summary>
        [Test]
        public void Join_SameMutant_AddsTheNumbers()
        {
            MutantResultData joined = Join(
                Result(1, RunnerOutcome.Survived), Result(1, RunnerOutcome.Survived), new MutantResultData { id = 1, outcome = RunnerOutcome.Crash });

            Assert.That(new[] { joined.total, joined.passed, joined.durationMs }, Is.EqualTo(new long[] { 6, 4, 20 }));
        }

        /// <summary>
        /// The parts stay as they were recorded, because the next Editor has to find the same ones on disk.
        /// </summary>
        [Test]
        public void Join_SameMutant_LeavesThePartsAsTheyAre()
        {
            MutantResultData first = Result(1, RunnerOutcome.Survived);

            Join(first, Result(1, RunnerOutcome.Killed, "A"));

            Assert.That(first.outcome, Is.EqualTo(RunnerOutcome.Survived));
            Assert.That(first.failedTests, Is.Empty);
            Assert.That(first.total, Is.EqualTo(3));
        }

        private static MutantResultData Join(params MutantResultData[] parts)
        {
            return MutantResults.Join(parts).Single();
        }

        private static string[] Split(string names)
        {
            return names.Split(',').Where(name => name.Length > 0).ToArray();
        }

        // The result of one test with mutant 1 as a search records it: the test "passed", "failed", or a setup "stopped" it.
        private static MutantResultData OfTest(string name, string ending)
        {
            return new MutantResultData
            {
                id = 1,
                outcome = ending == "passed" ? RunnerOutcome.Survived : RunnerOutcome.Killed,
                failedTests = ending == "failed" ? new[] { name } : new string[0],
                stoppedBySetUp = ending == "stopped" ? 1 : 0,
                lastStartedTest = name,
                total = 1,
                passed = ending == "passed" ? 1 : 0,
            };
        }

        private static MutantResultData Result(int id, string outcome, params string[] failed)
        {
            return new MutantResultData { id = id, outcome = outcome, failedTests = failed, total = 3, passed = 2, durationMs = 10 };
        }
    }
}
