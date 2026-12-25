using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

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

        /// <summary>
        /// Twice doubles its argument. The test does not call it itself but waits until a handler of the Editor's update has.
        /// </summary>
        [UnityTest]
        public IEnumerator Twice_CalledByAHandler_DoublesItsArgument()
        {
            int result = 0;
            SampleQueue.Enqueue(() => result = SampleWaits.Twice(4));

            yield return null;

            Assert.That(result, Is.EqualTo(8));
        }
    }
}
