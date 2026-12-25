using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class IdleWatchTests
    {
        private const int MutantCount = 3;
        private const int Updates = 10;

        private bool[] marks;
        private double seconds;

        [SetUp]
        public void SetUp()
        {
            marks = new bool[MutantCount];
            seconds = 100;
        }

        /// <summary>
        /// What runs in both halves of the watch runs again and again. What runs in only one of them, such as the last steps of the Editor's
        /// start, or ran before the watch, does not.
        /// </summary>
        [Test]
        public void ReachedOrNull_Over_ReturnsWhatRanInBothHalves()
        {
            IdleWatch watch = new IdleWatch(Exchange, MutantCount, () => seconds);
            Reach(2);

            bool[] atStart = watch.ReachedOrNull();
            Reach(0, 1);
            bool[] inFirstHalf = After(watch, 0.5, Updates);
            bool[] atHalf = After(watch, 0.5, Updates);
            Reach(1, 2);
            bool[] inSecondHalf = After(watch, 0.5, Updates);
            bool[] atEnd = After(watch, 0.5, 1);

            Assert.That(new[] { atStart, inFirstHalf, atHalf, inSecondHalf }, Is.All.Null);
            Assert.That(Enumerable.Range(0, MutantCount).Where(id => atEnd[id]), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>
        /// Just after its start the Editor can be busy for longer than half of the watch. Then the handlers have hardly had a turn, and the
        /// watch goes on until they have.
        /// </summary>
        [Test]
        public void ReachedOrNull_EditorWasBusy_WaitsForMoreUpdates()
        {
            IdleWatch watch = new IdleWatch(Exchange, MutantCount, () => seconds);

            watch.ReachedOrNull();
            bool[] afterBusyUpdate = After(watch, 5, 1);
            Reach(1);
            After(watch, 0, Updates);
            Reach(1);
            bool[] atEnd = After(watch, 5, Updates);

            Assert.That(afterBusyUpdate, Is.Null);
            Assert.That(atEnd, Is.EqualTo(new[] { false, true, false }));
        }

        // The time passes before the first of the updates. Returns what the watch tells when it is over.
        private bool[] After(IdleWatch watch, double passed, int updates)
        {
            seconds += passed;
            bool[] told = null;
            for (int i = 0; i < updates && told == null; i++)
            {
                told = watch.ReachedOrNull();
            }

            return told;
        }

        private void Reach(params int[] ids)
        {
            foreach (int id in ids)
            {
                marks[id] = true;
            }
        }

        private bool[] Exchange(bool[] next)
        {
            bool[] previous = marks;
            marks = next;
            return previous;
        }
    }
}
