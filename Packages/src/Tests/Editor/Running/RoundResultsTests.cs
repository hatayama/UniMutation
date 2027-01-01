using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class RoundResultsTests
    {
        private static readonly FailureSource Source = new FailureSource(new[] { "Game.Shop" }, new[] { "Game.Tests.ShopTests" });

        /// <summary>
        /// Each test has a result of its own for its mutant, in the order in which they ended. Only a failure of a check of the test
        /// counts as one, and a test that a setup stopped has not failed.
        /// </summary>
        [Test]
        public void ToList_HasTheResultOfEachTestForItsMutant()
        {
            RoundResults results = Results(("T.Passes", 3), ("T.Checks", 5), ("T.Throws", 7), ("T.SetUp", 9));

            results.Take(Failed("T.Throws", "Failed:Error", "System.Exception : no", "at Game.Shop.Buy () [0x00000] in A.cs:1"));
            results.Take(Failed("T.Checks", "Failed", "Expected: 1", ""));
            results.Take(Passed("T.Passes"));
            results.Take(Failed("T.SetUp", "Failed", "SetUp : Expected: 1", ""));

            Assert.That(results.ToList().Select(Described), Is.EqualTo(new[]
            {
                "T.Throws: 7 Killed, failed 1, by check 0, in setup 0, passed 0 of 1",
                "T.Checks: 5 Killed, failed 1, by check 1, in setup 0, passed 0 of 1",
                "T.Passes: 3 Survived, failed 0, by check 0, in setup 0, passed 1 of 1",
                "T.SetUp: 9 Killed, failed 0, by check 0, in setup 1, passed 0 of 1",
            }));
            Assert.That(results.ToList()[1].Result.lastStartedTest, Is.EqualTo("T.Checks"));
            Assert.That(results.ToList()[1].Result.durationMs, Is.EqualTo(500));
        }

        /// <summary>
        /// A guard that fired and a flood of log messages belong to the test in which they happened, and the flood is the cause when both
        /// did. The others keep their own outcome.
        /// </summary>
        [Test]
        public void ToList_GuardAndFlood_AreThoseOfTheirTest()
        {
            RoundResults results = Results(("T.Hangs", 1), ("T.Floods", 2), ("T.Passes", 3));

            results.TakeGuard("T.Hangs", "Loop");
            results.Take(Failed("T.Hangs", "Failed:Error", "stopped", ""));
            results.TakeGuard("T.Floods", "Entry");
            results.TakeLogFlood("T.Floods", "too many");
            results.Take(Failed("T.Floods", "Failed:Error", "stopped", ""));
            results.Take(Passed("T.Passes"));

            Assert.That(
                results.ToList().Select(ended => (ended.Result.outcome, ended.Result.guardKind, ended.Result.detail)),
                Is.EqualTo(new[] { (RunnerOutcome.TimeoutGuard, "Loop", ""), (RunnerOutcome.LogFlood, "", "too many"), (RunnerOutcome.Survived, "", "") }));
        }

        /// <summary>
        /// The framework reports a test that it repeats after each time, and at the end with the result that counts. The test keeps its
        /// place in the order.
        /// </summary>
        [Test]
        public void Take_SameTestAgain_CountsTheLastReport()
        {
            RoundResults results = Results(("T.Retried", 1), ("T.B", 2));

            results.Take(Failed("T.Retried", "Failed", "Expected: 1", ""));
            results.Take(Passed("T.B"));
            results.Take(Passed("T.Retried"));

            Assert.That(results.ToList().Select(Described), Is.EqualTo(new[]
            {
                "T.Retried: 1 Survived, failed 0, by check 0, in setup 0, passed 1 of 1",
                "T.B: 2 Survived, failed 0, by check 0, in setup 0, passed 1 of 1",
            }));
        }

        /// <summary>
        /// Tests that share a name are one test to the search, which failed when any of them did.
        /// </summary>
        [Test]
        public void Take_OtherTestOfTheSameName_JoinsThem()
        {
            RoundResults results = Results(("T.A", 1));
            TestReport failed = Failed("T.A", "Failed", "Expected: 1", "");
            TestReport passed = Passed("T.A");
            passed.Id = "other";

            results.Take(failed);
            results.Take(passed);

            Assert.That(results.ToList().Select(Described), Is.EqualTo(new[] { "T.A: 1 Killed, failed 1, by check 1, in setup 0, passed 1 of 2" }));
        }

        /// <summary>
        /// A test that is not in the round ran without a mutant, so it has no result.
        /// </summary>
        [Test]
        public void Take_TestThatIsNotInTheRound_IsLeftOut()
        {
            RoundResults results = Results(("T.A", 1));

            results.Take(Passed("T.Other"));
            results.TakeGuard("T.Other", "Loop");
            results.TakeLogFlood("T.Other", "too many");

            Assert.That(results.ToList(), Is.Empty);
        }

        private static RoundResults Results(params (string Test, int Mutant)[] tests)
        {
            return new RoundResults(
                SearchRound.WithMutants(tests.ToDictionary(test => test.Test, test => test.Mutant), new Dictionary<string, int>()), Source, _ => true);
        }

        private static TestReport Passed(string name)
        {
            return new TestReport { Id = name, FullName = name, Seconds = 0.5, HasPassed = true, ResultState = "Passed" };
        }

        private static TestReport Failed(string name, string resultState, string message, string stackTrace)
        {
            return new TestReport
            {
                Id = name, FullName = name, Seconds = 0.5, HasFailed = true, ResultState = resultState, Message = message, StackTrace = stackTrace,
            };
        }

        private static string Described((string Test, MutantResultData Result) ended)
        {
            MutantResultData result = ended.Result;
            return ended.Test + ": " + result.id + " " + result.outcome + ", failed " + result.failedTests.Length + ", by check "
                + result.failedByCheck.Length + ", in setup " + result.stoppedBySetUp + ", passed " + result.passed + " of " + result.total;
        }
    }
}
