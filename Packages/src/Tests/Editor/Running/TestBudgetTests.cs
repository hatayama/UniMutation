using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class TestBudgetTests
    {
        /// <summary>
        /// The tests of a mutant share their time, so that a mutant that makes each of them a little slower ends too.
        /// </summary>
        [Test]
        public void TestStarted_AfterOtherTests_HasWhatTheyLeft()
        {
            TestBudget budget = new TestBudget(10);

            Assert.That(budget.TestStarted(0), Is.EqualTo(10));
            budget.TestFinished(4);
            Assert.That(budget.TestStarted(4), Is.EqualTo(10));
            budget.TestFinished(9);

            Assert.That(budget.TestStarted(9), Is.EqualTo(10));
        }

        /// <summary>
        /// A one-time setup can take far longer than the tests of the mutant. Counted with them, it would use up their time, and every
        /// mutant of a fixture with a slow setup would look detected.
        /// </summary>
        [Test]
        public void TestStarted_AfterASlowSetup_HasLostNothing()
        {
            TestBudget budget = new TestBudget(10);
            Assert.That(budget.TestStarted(30), Is.EqualTo(40));
            budget.TestFinished(33);

            Assert.That(budget.TestStarted(90), Is.EqualTo(97));
        }

        /// <summary>
        /// A test that starts when those before it have used up the time is not to blame for the end of the run. Named as its cause, it
        /// would look like one that detected the mutant.
        /// </summary>
        [TestCase(9, false)]
        [TestCase(10, true)]
        [TestCase(12, true)]
        public void IsUsedUp_AfterATest_TellsWhetherTheNextHasTime(double seconds, bool expected)
        {
            TestBudget budget = new TestBudget(10);
            bool atTheStart = budget.IsUsedUp;

            budget.TestStarted(0);
            budget.TestFinished(seconds);

            Assert.That(atTheStart, Is.False);
            Assert.That(budget.IsUsedUp, Is.EqualTo(expected));
        }

        /// <summary>
        /// The framework reports the tests that a failed setup skips as finished, but never starts them.
        /// </summary>
        [Test]
        public void TestFinished_NotStarted_TakesNothing()
        {
            TestBudget budget = new TestBudget(10);
            budget.TestStarted(0);
            budget.TestFinished(4);

            budget.TestFinished(50);

            Assert.That(budget.TestStarted(50), Is.EqualTo(56));
        }
    }
}
