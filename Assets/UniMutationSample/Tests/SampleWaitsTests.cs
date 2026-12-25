using System;
using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleWaitsTests
    {
        /// <summary>
        /// CountAsync throws for a negative count. The check waits for the task on the main thread, so it never ends when the task goes
        /// on in the next update instead.
        /// </summary>
        [Test]
        public void CountAsync_NegativeCount_Throws()
        {
            Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => SampleWaits.CountAsync(-1));
        }

        /// <summary>
        /// Twice doubles its argument. It runs right after the test that waits.
        /// </summary>
        [Test]
        public void Twice_DoublesItsArgument()
        {
            Assert.That(SampleWaits.Twice(3), Is.EqualTo(6));
        }
    }
}
