using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools;

namespace UniMutationSample.Tests
{
    public class SampleLoopsTests
    {
        /// <summary>
        /// Moves the handlers of the E2E test behind the others while the tests run. This fixture runs first.
        /// </summary>
        [OneTimeSetUp]
        public void MoveHandlers()
        {
            SampleUpdateHandler.Register();
        }

        /// <summary>
        /// CountUp counts to n.
        /// </summary>
        [Test]
        public void CountUp_CountsToN()
        {
            Assert.That(SampleLoops.CountUp(3), Is.EqualTo(3));
        }

        /// <summary>
        /// Depth counts the levels of its recursion.
        /// </summary>
        [Test]
        public void Depth_CountsLevels()
        {
            Assert.That(SampleLoops.Depth(3), Is.EqualTo(3));
        }

        /// <summary>
        /// A loop in the test that calls Step on every turn reaches ten.
        /// </summary>
        [Test]
        public void Step_LoopReachesTen()
        {
            int v = 0;
            while (v < 10)
            {
                v = SampleLoops.Step(v);
            }

            Assert.That(v, Is.EqualTo(10));
        }

        /// <summary>
        /// A loop in the test that never calls back into the target reaches the limit Limit returns.
        /// </summary>
        [Test]
        public void Limit_LoopReachesLimit()
        {
            long limit = SampleLoops.Limit();
            long v = 0;
            while (v != limit)
            {
                v = v + 2;
            }

            Assert.That(v, Is.EqualTo(8));
        }

        /// <summary>
        /// A test that waits one frame per turn reaches the frame count FrameTarget returns.
        /// </summary>
        [UnityTest]
        public IEnumerator FrameTarget_WaitsFrames()
        {
            int target = SampleLoops.FrameTarget();
            int frames = 0;
            while (frames != target)
            {
                frames = frames + 1;
                yield return null;
            }

            Assert.That(frames, Is.EqualTo(3));
        }

        /// <summary>
        /// Runs no code of the sample. It waits for so long that everything has had its turn that the Editor runs by itself in the E2E test
        /// that asks for it.
        /// </summary>
        [UnityTest]
        public IEnumerator Wait_ChecksNothing()
        {
            double end = EditorApplication.timeSinceStartup + 1;
            while (EditorApplication.timeSinceStartup < end)
            {
                yield return null;
            }
        }

        /// <summary>
        /// WarnEach logs one warning per item and counts them.
        /// </summary>
        [Test]
        public void WarnEach_WarnsEachItem()
        {
            Assert.That(SampleLoops.WarnEach(3), Is.EqualTo(3));
        }
    }
}
