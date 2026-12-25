using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class AftermathTests
    {
        private double seconds;
        private List<double> collections;
        private Aftermath aftermath;

        [SetUp]
        public void SetUp()
        {
            seconds = 100;
            collections = new List<double>();
            aftermath = new Aftermath(() => seconds, () => collections.Add(seconds));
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

        private bool IsOverAt(double now, double patience)
        {
            seconds = now;
            return aftermath.IsOver(patience);
        }
    }
}
