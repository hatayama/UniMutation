using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleShelfTests
    {
        /// <summary>
        /// Runs Take and checks nothing. It fails with the mutant only because Take then throws: the example of a test that looks
        /// useful and is not.
        /// </summary>
        [Test]
        public void Take_ChecksNothing()
        {
            SampleShelf.Take(1);
        }

        /// <summary>
        /// Runs Report and checks nothing. It fails with two of the mutants only because Report then logs an error.
        /// </summary>
        [Test]
        public void Report_ChecksNothing()
        {
            SampleShelf.Report(0);
        }

        /// <summary>
        /// Runs Hold and checks nothing. It fails with the mutant only because the assert in Hold then logs, as any caller of
        /// Hold would: the example of a test that fails only when a precondition breaks.
        /// </summary>
        [Test]
        public void Hold_ChecksNothing()
        {
            SampleShelf.Hold("first");
        }
    }
}
