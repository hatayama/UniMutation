using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class CodeThatRunsOnceTests
    {
        /// <summary>
        /// A mutant that the same tests, or some of them, did not pass in a run of the original code does not have to run: they would not
        /// pass it with the mutant on either.
        /// </summary>
        [TestCase("T.A")]
        [TestCase("T.A", "T.B")]
        public void Includes_NotPassedByTheSameTests_IsTrue(params string[] tests)
        {
            CodeThatRunsOnce code = new CodeThatRunsOnce();
            code.Add(new[] { "T.A", "T.B" }, new[] { false, true });

            Assert.That(code.Includes(0, tests), Is.True);
        }

        /// <summary>
        /// Code that the tests came to again can run with its mutant.
        /// </summary>
        [Test]
        public void Includes_Passed_IsFalse()
        {
            CodeThatRunsOnce code = new CodeThatRunsOnce();
            code.Add(new[] { "T.A" }, new[] { false, true });

            Assert.That(code.Includes(1, new[] { "T.A" }), Is.False);
        }

        /// <summary>
        /// A test that was not in the run may come to the code again.
        /// </summary>
        [Test]
        public void Includes_AnotherTest_IsFalse()
        {
            CodeThatRunsOnce code = new CodeThatRunsOnce();
            code.Add(new[] { "T.A" }, new[] { false, true });

            Assert.That(code.Includes(0, new[] { "T.A", "T.B" }), Is.False);
        }

        /// <summary>
        /// The marks of a run stay as they were when the next run uses the same array.
        /// </summary>
        [Test]
        public void Add_MarksChangeLater_KeepsThoseOfTheRun()
        {
            CodeThatRunsOnce code = new CodeThatRunsOnce();
            bool[] marks = { false };
            code.Add(new[] { "T.A" }, marks);
            marks[0] = true;

            Assert.That(code.Includes(0, new[] { "T.A" }), Is.True);
        }
    }
}
