using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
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

        /// <summary>
        /// A handler of the Editor's update counts to 3 while the test waits. With the mutant it never gets there. The guard then throws in
        /// every call of the handler, so the log fills up although neither the test nor the code logs anything. It has to be an async test,
        /// because the test framework ends the others at the first exception in the log.
        /// </summary>
        [Test]
        public async Task After_CalledByAHandlerInEveryUpdate_CountsUp()
        {
            int number = 0;
            void Count() => number = SampleWaits.After(number);

            // A test that UniMutation has stopped goes on by itself. It must not do so for good.
            double end = EditorApplication.timeSinceStartup + 30;
            EditorApplication.update += Count;
            try
            {
                while (number < 3 && EditorApplication.timeSinceStartup < end)
                {
                    await Task.Yield();
                }
            }
            finally
            {
                EditorApplication.update -= Count;
            }

            Assert.That(number, Is.GreaterThanOrEqualTo(3));
        }
    }
}
