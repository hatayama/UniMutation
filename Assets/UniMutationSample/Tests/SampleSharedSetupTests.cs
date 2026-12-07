using NUnit.Framework;

namespace UniMutationSample.Tests.Shared
{
    /// <summary>
    /// Runs once around all the fixtures of its namespace.
    /// </summary>
    [SetUpFixture]
    public class SampleSharedSetup
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            Assert.That(SampleSetup.IsStarted(), Is.True);
        }
    }

    public class SampleSharedSetupTests
    {
        /// <summary>
        /// Runs no code of the sample. Only the setup of its namespace does.
        /// </summary>
        [Test]
        public void SharedSetup_ChecksNothing()
        {
        }
    }
}
