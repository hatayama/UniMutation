using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleStateTests
    {
        [SetUp]
        public void SetUp()
        {
            Assert.That(SampleState.IsOpen, Is.False, "an earlier test left the state open");
        }

        /// <summary>
        /// Close leaves the state closed. A mutant that leaves it open makes the setup fail from then on, also without the
        /// mutant.
        /// </summary>
        [Test]
        public void Close_IsClosed()
        {
            SampleState.Close();

            Assert.That(SampleState.IsOpen, Is.False);
        }
    }
}
