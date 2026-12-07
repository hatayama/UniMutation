using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleSetupTests
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            Assert.That(SampleSetup.IsOpen(), Is.True);
        }

        [SetUp]
        public void SetUp()
        {
            Assert.That(SampleSetup.IsReady(), Is.True);
        }

        /// <summary>
        /// Checks nothing. Only the setups can make it fail, and then it does not run.
        /// </summary>
        [Test]
        public void Setup_ChecksNothing()
        {
        }
    }
}
