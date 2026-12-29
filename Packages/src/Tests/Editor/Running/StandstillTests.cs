using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class StandstillTests
    {
        private double now;

        [SetUp]
        public void SetUp()
        {
            now = 1000;
        }

        /// <summary>
        /// A run has to run again when nothing had its turn for a while, whoever notices that first: the thread that looks at the time all
        /// the time, or the end of the run, which can come before that thread has its turn.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void RunEnds_AfterAStandstill_HasToRunAgain(bool isSeenByTheThread)
        {
            Standstill standstill = new Standstill(() => now);
            standstill.RunStarts();
            LookFor(standstill, 3);
            now += 60;
            if (isSeenByTheThread)
            {
                LookFor(standstill, 3);
            }

            Assert.That(standstill.RunEnds(), Is.True);
        }

        /// <summary>
        /// A long run counts when the thread had its turn all the time, also when it had to wait a little for it.
        /// </summary>
        [Test]
        public void RunEnds_WithoutAStandstill_Counts()
        {
            Standstill standstill = new Standstill(() => now);
            standstill.RunStarts();
            LookFor(standstill, 60);
            now += 4;

            Assert.That(standstill.RunEnds(), Is.False);
        }

        /// <summary>
        /// A standstill before the run says nothing about it, whether the thread has seen it or not.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void RunEnds_StandstillBeforeTheRun_Counts(bool isSeenByTheThread)
        {
            Standstill standstill = new Standstill(() => now);
            now += 60;
            if (isSeenByTheThread)
            {
                standstill.Look();
            }

            standstill.RunStarts();
            LookFor(standstill, 3);

            Assert.That(standstill.RunEnds(), Is.False);
        }

        /// <summary>
        /// The computer's clock can be set back. That is no standstill, and the next one is noticed all the same.
        /// </summary>
        [Test]
        public void RunEnds_ClockWasSetBack_OnlyCountsWithoutAStandstill()
        {
            Standstill standstill = new Standstill(() => now);
            standstill.RunStarts();
            now -= 3600;

            Assert.That(standstill.RunEnds(), Is.False);

            standstill.RunStarts();
            now += 60;

            Assert.That(standstill.RunEnds(), Is.True);
        }

        /// <summary>
        /// When the runs themselves keep every thread waiting, they do so every time. After a few times in a row they count, or a run would
        /// never end and all the others would take several times as long. A run without a standstill shows that this is over.
        /// </summary>
        [Test]
        public void RunEnds_StandstillEveryTime_CountsUntilOneWithout()
        {
            Standstill standstill = new Standstill(() => now);

            bool[] runAgain = Enumerable.Range(0, 6).Select(_ => EndAfterAStandstill(standstill)).ToArray();
            standstill.RunStarts();
            bool runsAgainWithoutOne = standstill.RunEnds();

            Assert.That(runAgain, Is.EqualTo(new[] { true, true, true, false, false, false }));
            Assert.That(runsAgainWithoutOne, Is.False);
            Assert.That(EndAfterAStandstill(standstill), Is.True);
        }

        private bool EndAfterAStandstill(Standstill standstill)
        {
            standstill.RunStarts();
            now += 60;
            return standstill.RunEnds();
        }

        // The thread has its turn once a second.
        private void LookFor(Standstill standstill, int seconds)
        {
            for (int second = 0; second < seconds; second++)
            {
                now += 1;
                standstill.Look();
            }
        }
    }
}
