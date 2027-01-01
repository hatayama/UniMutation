using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class OutcomeClassifierTests
    {
        private const int Baseline = 14;

        /// <summary>
        /// A log flood is recorded as the cause even though the runner then fires a guard to stop the flooding test.
        /// </summary>
        [Test]
        public void Classify_LogFloodWinsOverGuard()
        {
            Assert.That(Classify(true, true, "Loop", Baseline, 1).Outcome, Is.EqualTo(RunnerOutcome.LogFlood));
        }

        /// <summary>
        /// A log flood is the cause even when the stopped run also reports another number of tests.
        /// </summary>
        [Test]
        public void Classify_LogFloodWinsOverCountMismatch()
        {
            Assert.That(Classify(true, false, "", 3, 0).Outcome, Is.EqualTo(RunnerOutcome.LogFlood));
        }

        /// <summary>
        /// A mutant a guard had to stop timed out, even if the tests then passed because the code under test caught the
        /// guard's exception.
        /// </summary>
        [Test]
        public void Classify_GuardFiredEvenIfTestsPassed()
        {
            OutcomeClassification classification = Classify(false, true, "Entry", Baseline, 0);

            Assert.That(classification.Outcome, Is.EqualTo(RunnerOutcome.TimeoutGuard));
            Assert.That(classification.GuardKind, Is.EqualTo("Entry"));
        }

        /// <summary>
        /// A guard that fired explains a run that stopped early, so it wins over a test count that differs.
        /// </summary>
        [Test]
        public void Classify_GuardWinsOverCountMismatch()
        {
            Assert.That(Classify(false, true, "Stack", 3, 1).Outcome, Is.EqualTo(RunnerOutcome.TimeoutGuard));
        }

        /// <summary>
        /// A run in which no test ran is an error, not a survivor.
        /// </summary>
        [Test]
        public void Classify_ZeroTestsIsRuntimeError()
        {
            OutcomeClassification classification = Classify(false, false, "", 0, 0);

            Assert.That(classification.Outcome, Is.EqualTo(RunnerOutcome.RuntimeError));
            Assert.That(classification.Detail, Is.EqualTo("test count 0 != expected 14"));
        }

        /// <summary>
        /// A run with more tests than the baseline is an error even if some failed, since the failures may come from
        /// tests the baseline never ran.
        /// </summary>
        [Test]
        public void Classify_CountMismatchWinsOverFailures()
        {
            Assert.That(Classify(false, false, "", 20, 2).Outcome, Is.EqualTo(RunnerOutcome.RuntimeError));
        }

        /// <summary>
        /// A failing test with the baseline's number of tests kills the mutant.
        /// </summary>
        [Test]
        public void Classify_FailureIsKilled()
        {
            Assert.That(Classify(false, false, "", Baseline, 1).Outcome, Is.EqualTo(RunnerOutcome.Killed));
        }

        /// <summary>
        /// All of the baseline's tests passing means the mutant survived.
        /// </summary>
        [Test]
        public void Classify_AllPassedIsSurvived()
        {
            OutcomeClassification classification = Classify(false, false, "", Baseline, 0);

            Assert.That(classification.Outcome, Is.EqualTo(RunnerOutcome.Survived));
            Assert.That(classification.GuardKind, Is.EqualTo(""));
            Assert.That(classification.Detail, Is.EqualTo(""));
        }

        /// <summary>
        /// Tests that passed without coming to the mutated code say nothing about the mutant.
        /// </summary>
        [Test]
        public void Classify_AllPassedWithoutTheMutant_RunsOnce()
        {
            Assert.That(OutcomeClassifier.Classify(false, false, null, Baseline, Baseline, 0, false).Outcome, Is.EqualTo(RunnerOutcome.RunsOnce));
        }

        /// <summary>
        /// A failure can have kept the tests from the mutated code, so it is not taken for code that runs only once.
        /// </summary>
        [Test]
        public void Classify_FailureWithoutTheMutant_IsKilled()
        {
            Assert.That(OutcomeClassifier.Classify(false, false, null, Baseline, Baseline, 1, false).Outcome, Is.EqualTo(RunnerOutcome.Killed));
        }

        private static OutcomeClassification Classify(bool logFlood, bool guardFired, string guardKind, int total, int failed)
        {
            return OutcomeClassifier.Classify(logFlood, guardFired, guardKind, total, Baseline, failed, true);
        }
    }
}
