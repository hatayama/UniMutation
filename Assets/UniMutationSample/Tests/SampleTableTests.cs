using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleTableTests
    {
        /// <summary>
        /// Checks the value, but the code behind it does not run again with its mutants.
        /// </summary>
        [Test]
        public void GetWidth_IsThirteen()
        {
            Assert.That(SampleTable.GetWidth(), Is.EqualTo(13));
        }

        /// <summary>
        /// The same for a value that is made when it is needed.
        /// </summary>
        [Test]
        public void GetHeight_IsSeven()
        {
            Assert.That(SampleTable.GetHeight(), Is.EqualTo(7));
        }
    }
}
