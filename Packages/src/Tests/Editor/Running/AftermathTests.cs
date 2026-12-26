using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class AftermathTests
    {
        private double seconds;
        private double secondsOfCollection;
        private List<double> collections;
        private Aftermath aftermath;

        [SetUp]
        public void SetUp()
        {
            seconds = 100;
            secondsOfCollection = 0;
            collections = new List<double>();
            aftermath = new Aftermath(() => seconds, Collect, 4);
        }

        /// <summary>
        /// What has been left behind is found at once, and it is over with the next update, before which the main thread logs what was
        /// passed on to it.
        /// </summary>
        [Test]
        public void IsOver_WithoutPatience_CollectsAndTakesOneUpdate()
        {
            bool[] isOver = new[] { 100.0, 100.0 }.Select(now => IsOverAt(now, 0)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { false, true }));
            Assert.That(collections, Is.EqualTo(new[] { 100.0 }));
        }

        /// <summary>
        /// Tasks that still run get the given time to end, and only then the garbage collector looks for them.
        /// </summary>
        [Test]
        public void IsOver_WithPatience_CollectsAfterThatTime()
        {
            bool[] isOver = new[] { 100, 100.5, 101, 101.25 }.Select(now => IsOverAt(now, 1)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { false, false, false, true }));
            Assert.That(collections, Is.EqualTo(new[] { 101.0 }));
        }

        /// <summary>
        /// Each time is one of its own, however long ago the last one was.
        /// </summary>
        [Test]
        public void IsOver_AskedAgainLater_StartsAnew()
        {
            foreach (double now in new[] { 100.0, 101.0, 101.0 })
            {
                IsOverAt(now, 1);
            }

            bool[] isOver = new[] { 300, 300.5, 301, 301 }.Select(now => IsOverAt(now, 1)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { false, false, false, true }));
            Assert.That(collections, Is.EqualTo(new[] { 101.0, 301.0 }));
        }

        /// <summary>
        /// After a collection that took a second, none is made for four, because it rests for four times as long as one takes.
        /// </summary>
        [Test]
        public void IsOver_AfterASlowCollection_CollectsAgainOnlyLater()
        {
            CollectSlowlyAt100();

            bool[] isOver = new[] { 101, 104.5, 105, 106 }.Select(now => IsOverAt(now, 0)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { true, true, false, true }));
            Assert.That(collections, Is.EqualTo(new[] { 100.0, 105.0 }));
        }

        /// <summary>
        /// With patience nothing may be left behind, however long the last collection took.
        /// </summary>
        [Test]
        public void IsOver_WithPatienceAfterASlowCollection_CollectsAgain()
        {
            CollectSlowlyAt100();

            bool[] isOver = new[] { 101.0, 102.0, 103.0 }.Select(now => IsOverAt(now, 1)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { false, false, true }));
            Assert.That(collections, Is.EqualTo(new[] { 100.0, 102.0 }));
        }

        /// <summary>
        /// Before a mutant runs a second time nothing may be left behind either, and nobody has to wait for that.
        /// </summary>
        [Test]
        public void EndRest_AfterASlowCollection_CollectsAtOnce()
        {
            CollectSlowlyAt100();

            aftermath.EndRest();
            bool[] isOver = new[] { 101.0, 102.0, 102.0 }.Select(now => IsOverAt(now, 0)).ToArray();

            Assert.That(isOver, Is.EqualTo(new[] { false, true, true }));
            Assert.That(collections, Is.EqualTo(new[] { 100.0, 101.0 }));
        }

        // It takes a second, and it is over with the next update.
        private void CollectSlowlyAt100()
        {
            secondsOfCollection = 1;
            IsOverAt(100, 0);
            IsOverAt(101, 0);
        }

        private bool IsOverAt(double now, double patience)
        {
            seconds = now;
            return aftermath.IsOver(patience);
        }

        private void Collect()
        {
            collections.Add(seconds);
            seconds += secondsOfCollection;
        }
    }
}
