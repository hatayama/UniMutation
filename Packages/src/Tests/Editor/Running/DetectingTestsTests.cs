using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class DetectingTestsTests
    {
        /// <summary>
        /// The tests that detected a mutant are those the report credits: the ones that failed, the one a timeout stopped,
        /// and none when the run could not be judged.
        /// </summary>
        [TestCase(RunnerOutcome.Killed, "T.Last", "T.A,T.B")]
        [TestCase(RunnerOutcome.Survived, "T.Last", "")]
        [TestCase(RunnerOutcome.TimeoutGuard, "T.Last", "T.A,T.B")]
        [TestCase(RunnerOutcome.TimeoutRunDeadline, "T.Last", "T.A,T.B,T.Last")]
        [TestCase(RunnerOutcome.TimeoutRunDeadline, "T.B", "T.A,T.B")]
        [TestCase(RunnerOutcome.TimeoutWatchdog, "T.Last", "T.Last")]
        [TestCase(RunnerOutcome.LogFlood, "T.Last", "")]
        [TestCase(RunnerOutcome.MemoryLimit, "T.Last", "")]
        [TestCase(RunnerOutcome.Crash, "T.Last", "")]
        [TestCase(RunnerOutcome.RuntimeError, "T.Last", "")]
        [TestCase(RunnerOutcome.NoCoverage, "", "")]
        public void Of_FailedTests(string outcome, string lastStarted, string expected)
        {
            MutantResultData result = new MutantResultData
            {
                outcome = outcome,
                failedTests = outcome == RunnerOutcome.Survived ? new string[0] : new[] { "T.A", "T.B" },
                lastStartedTest = lastStarted,
            };

            Assert.That(string.Join(",", DetectingTests.Of(result)), Is.EqualTo(expected));
        }

        /// <summary>
        /// Only the tests whose check failed detected the mutant by a check: not the others that failed, and not the one a timeout
        /// stopped. When the run could not be judged, none did.
        /// </summary>
        [TestCase(RunnerOutcome.Killed, "T.A")]
        [TestCase(RunnerOutcome.TimeoutGuard, "T.A")]
        [TestCase(RunnerOutcome.TimeoutRunDeadline, "T.A")]
        [TestCase(RunnerOutcome.TimeoutWatchdog, "")]
        [TestCase(RunnerOutcome.LogFlood, "")]
        public void ByCheck_FailedTests(string outcome, string expected)
        {
            MutantResultData result = new MutantResultData
            {
                outcome = outcome, failedTests = new[] { "T.A", "T.B" }, failedByCheck = new[] { "T.A" }, lastStartedTest = "T.Last",
            };

            Assert.That(string.Join(",", DetectingTests.ByCheck(result)), Is.EqualTo(expected));
        }

        /// <summary>
        /// A guard timeout in which no test failed, because the code caught the guard's exception, is credited to the test
        /// that ran last, and to none when that is unknown.
        /// </summary>
        [TestCase("T.Last", "T.Last")]
        [TestCase("", "")]
        public void Of_GuardWithoutFailedTests(string lastStarted, string expected)
        {
            MutantResultData result = new MutantResultData { outcome = RunnerOutcome.TimeoutGuard, lastStartedTest = lastStarted };

            Assert.That(string.Join(",", DetectingTests.Of(result)), Is.EqualTo(expected));
        }

        /// <summary>
        /// When a setup failed and no test did, no test detected the mutant, whether or not a guard stopped the setup.
        /// </summary>
        [TestCase(RunnerOutcome.Killed)]
        [TestCase(RunnerOutcome.TimeoutGuard)]
        public void Of_OnlyASetupFailed_IsNone(string outcome)
        {
            MutantResultData result = new MutantResultData { outcome = outcome, lastStartedTest = "T.Last", stoppedBySetUp = 2 };

            Assert.That(DetectingTests.Of(result), Is.Empty);
        }
    }
}
