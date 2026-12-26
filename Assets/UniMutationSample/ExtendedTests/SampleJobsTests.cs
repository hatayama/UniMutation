using NUnit.Framework;
using UnityEngine;

namespace UniMutationSample.ExtendedTests
{
    public class SampleJobsTests
    {
        // Whether a job has been started and has not failed yet. It outlives the tests of a mutant.
        private static bool isJobLeft;

        /// <summary>
        /// Start does nothing when there is nothing to do.
        /// </summary>
        [Test]
        public void Start_NoJobs_StartsNone()
        {
            isJobLeft = false;

            SampleJobs.Start(0, () => isJobLeft = true);

            Assert.That(isJobLeft, Is.False);
        }

        /// <summary>
        /// Same returns the number. A job that an earlier test has started fails while this one runs.
        /// </summary>
        [Test]
        public void Same_WhileAJobFails_ReturnsTheNumber()
        {
            if (isJobLeft)
            {
                isJobLeft = false;
                Debug.LogError("a job of an earlier test has failed");
            }

            Assert.That(SampleJobs.Same(3), Is.EqualTo(3));
        }
    }
}
