using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class GuardDeadlineTests
    {
        private const long Guard = 10;

        /// <summary>
        /// A test that is slow without mutants keeps that time and gets the guard's on top. With the guard's alone, every mutant
        /// that its later code passes would look detected.
        /// </summary>
        [Test]
        public void TestStarted_AddsTheTimeOfTheTestWithoutMutants()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.TestStarted("Slow", 0);
            deadline.TestFinished(50);
            deadline.TestStarted("Fast", 50);
            deadline.TestFinished(51);

            deadline.RunStarted(100, false);

            Assert.That(deadline.TestStarted("Slow", 100), Is.EqualTo(160));
            deadline.TestFinished(140);
            Assert.That(deadline.TestStarted("Fast", 140), Is.EqualTo(151));
        }

        /// <summary>
        /// Between the tests, the framework picks the next ones and the setups of fixtures run. That may take as long as the
        /// longest such time without mutants, and the guard's on top.
        /// </summary>
        [Test]
        public void BetweenTests_AddsTheLongestTimeWithoutMutants()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.SuiteChanged(5);
            deadline.SuiteChanged(35);
            deadline.TestStarted("A", 40);
            deadline.TestFinished(90);
            deadline.SuiteChanged(91);

            Assert.That(deadline.RunStarted(100, false), Is.EqualTo(140));
            Assert.That(deadline.SuiteChanged(120), Is.EqualTo(160));
            deadline.TestStarted("A", 120);
            Assert.That(deadline.TestFinished(130), Is.EqualTo(170));
        }

        /// <summary>
        /// When the tests run without mutants once more, only the last time counts. The computer can have slept the first time, and a mutant
        /// that hangs would have as long as that.
        /// </summary>
        [Test]
        public void RunWithoutMutantsAgain_OnlyTheLastOneCounts()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.TestStarted("A", 5000);
            deadline.TestFinished(9000);
            deadline.RunStarted(9000, true);
            deadline.TestStarted("A", 9003);
            deadline.TestFinished(9005);

            Assert.That(deadline.RunStarted(9100, false), Is.EqualTo(9113));
            Assert.That(deadline.TestStarted("A", 9100), Is.EqualTo(9112));
        }

        /// <summary>
        /// Only the run without mutants is measured. A mutant that is slow must not give the next ones more time.
        /// </summary>
        [Test]
        public void RunWithAMutant_IsNotMeasured()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.TestStarted("A", 1);
            deadline.TestFinished(2);

            deadline.RunStarted(100, false);
            deadline.TestStarted("A", 180);
            deadline.TestFinished(290);

            Assert.That(deadline.RunStarted(300, false), Is.EqualTo(311));
            Assert.That(deadline.TestStarted("A", 300), Is.EqualTo(311));
        }

        /// <summary>
        /// Tests can share a name, and the framework can run one several times. The slowest of them counts.
        /// </summary>
        [Test]
        public void TestStarted_SeveralTestsOfOneName_AddsTheSlowest()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.TestStarted("A", 0);
            deadline.TestFinished(30);
            deadline.TestStarted("A", 30);
            deadline.TestFinished(35);

            deadline.RunStarted(100, false);

            Assert.That(deadline.TestStarted("A", 100), Is.EqualTo(140));
        }

        /// <summary>
        /// The limits that are not the guard's start from the same time: how long the test, or what runs between two tests, took
        /// without mutants.
        /// </summary>
        [Test]
        public void LongestWithoutMutant_IsThatOfWhatRunsNow()
        {
            GuardDeadline deadline = new GuardDeadline(Guard);
            deadline.RunStarted(0, true);
            deadline.SuiteChanged(7);
            deadline.TestStarted("A", 8);
            deadline.TestFinished(48);

            deadline.RunStarted(100, false);
            Assert.That(deadline.LongestWithoutMutant, Is.EqualTo(7));
            deadline.SuiteChanged(101);
            Assert.That(deadline.LongestWithoutMutant, Is.EqualTo(7));
            deadline.TestStarted("A", 102);
            Assert.That(deadline.LongestWithoutMutant, Is.EqualTo(40));
            deadline.TestFinished(103);
            Assert.That(deadline.LongestWithoutMutant, Is.EqualTo(7));
        }
    }
}
