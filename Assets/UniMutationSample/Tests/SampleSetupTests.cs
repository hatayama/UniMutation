using System;
using System.Threading;
using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleSetupTests
    {
        // The E2E tests set the variable to the milliseconds that this setup takes on top, to have one that takes long without mutants.
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            if (int.TryParse(Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_SLOW_SETUP"), out int milliseconds))
            {
                Thread.Sleep(milliseconds);
            }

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
