using NUnit.Framework;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Session
{
    public class RunningMutantTests
    {
        /// <summary>
        /// The mutant and the test come back as they were written, whatever the test is called.
        /// </summary>
        [TestCase(42, "T.A")]
        [TestCase(42, "")]
        [TestCase(42, "T.A(\"line\nbreak\r\n and 日本語\")")]
        [TestCase(-1, "T.A")]
        public void ParseOrNull_WrittenText_GivesTheMutantAndTheTest(int mutantId, string testName)
        {
            RunningMutant parsed = RunningMutant.ParseOrNull(new RunningMutant(mutantId, testName).ToText());

            Assert.That(parsed.MutantId, Is.EqualTo(mutantId));
            Assert.That(parsed.TestName, Is.EqualTo(testName));
        }

        /// <summary>
        /// An Editor that ended before it wrote the whole text, or anything, leaves no mutant.
        /// </summary>
        [TestCase("")]
        [TestCase("4")]
        [TestCase("T.A")]
        [TestCase("T.A\n4")]
        public void ParseOrNull_NothingWhole_IsNull(string text)
        {
            Assert.That(RunningMutant.ParseOrNull(text), Is.Null);
        }
    }
}
