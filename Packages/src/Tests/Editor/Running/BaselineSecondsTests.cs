using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class BaselineSecondsTests
    {
        /// <summary>
        /// The time that the run spent outside the tests is shared equally, so that a selection of fast tests is not expected to
        /// take only their own durations.
        /// </summary>
        [Test]
        public void Measure_SharesTheTimeOutsideTheTests()
        {
            Dictionary<string, double> seconds = BaselineSeconds.Measure(new List<(string, double)> { ("A", 1), ("B", 3) }, 10);

            Assert.That(seconds["A"], Is.EqualTo(4));
            Assert.That(seconds["B"], Is.EqualTo(6));
        }

        /// <summary>
        /// A test that ran more than once, such as one in two fixtures of the same name, takes the time of each run.
        /// </summary>
        [Test]
        public void Measure_AddsUpATestThatRanTwice()
        {
            Dictionary<string, double> seconds = BaselineSeconds.Measure(new List<(string, double)> { ("A", 1), ("A", 2) }, 3);

            Assert.That(seconds, Has.Count.EqualTo(1));
            Assert.That(seconds["A"], Is.EqualTo(3));
        }
    }
}
