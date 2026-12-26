using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class RunFailuresTests
    {
        private const string LoggedError = "Unhandled log message: '[Error] no'. Use UnityEngine.TestTools.LogAssert.Expect";

        private static readonly FailureSource Source = new FailureSource(new[] { "Game.Shop" }, new[] { "Game.ShopTests" });

        /// <summary>
        /// A test that failed by itself, or whose teardown found something wrong after it, counts as failed.
        /// </summary>
        [TestCase("Failed", "Expected: 1")]
        [TestCase("Failed:Error", "System.Exception : SetUp : no")]
        [TestCase("Failed:Error", "TearDown : System.Exception : left open")]
        [TestCase("Failed", "AfterTest : Expected: 1")]
        [TestCase("Failed", null)]
        public void Add_TestThatRan_IsFailed(string resultState, string message)
        {
            RunFailures failures = new RunFailures(Source);

            failures.Add("T.A", resultState, message, null);

            Assert.That(failures.Failed, Is.EqualTo(new[] { "T.A" }));
            Assert.That(failures.Stopped, Is.Empty);
        }

        /// <summary>
        /// A test that did not run because a setup of it or of its fixture failed is kept apart, but the run still has a failure.
        /// </summary>
        [TestCase("Failed(Parent)", "OneTimeSetUp: Expected: 1")]
        [TestCase("Failed:Error(Parent)", "OneTimeSetUp: System.Exception : no")]
        [TestCase("Failed", "SetUp : Expected: 1")]
        [TestCase("Failed:Error", "SetUp : System.Exception : no")]
        [TestCase("Failed:Error", "BeforeTest : System.Exception : no")]
        public void Add_TestThatASetupStopped_IsStopped(string resultState, string message)
        {
            RunFailures failures = new RunFailures(Source);

            failures.Add("T.A", resultState, message, null);

            Assert.That(failures.Failed, Is.Empty);
            Assert.That(failures.Stopped, Is.EqualTo(new[] { "T.A" }));
            Assert.That(failures.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that share a name are one test to the rest of the run, which failed when any of them did.
        /// </summary>
        [Test]
        public void Add_SharedName_IsFailedWhenOneRan()
        {
            RunFailures failures = new RunFailures(Source);

            failures.Add("T.A", "Failed(Parent)", "OneTimeSetUp: no", null);
            failures.Add("T.A", "Failed", "Expected: 1", null);

            Assert.That(failures.Failed, Is.EqualTo(new[] { "T.A" }));
            Assert.That(failures.Stopped, Is.Empty);
        }

        /// <summary>
        /// A test that failed because the target threw is apart from one whose check failed. Of tests that share a name, one check
        /// is enough.
        /// </summary>
        [Test]
        public void Add_ExceptionFromTheTarget_IsNotByCheck()
        {
            RunFailures failures = new RunFailures(Source);

            failures.Add("T.Threw", "Failed:Error", "System.Exception : no", "at Game.Shop.Buy () [0x00000] in B.cs:1");
            failures.Add("T.Both", "Failed:Error", "System.Exception : no", "at Game.Shop.Buy () [0x00000] in B.cs:1");
            failures.Add("T.Both", "Failed", "Expected: 1", "at Game.ShopTests.Both () [0x00000] in A.cs:1");
            failures.Add("T.Stopped", "Failed", "SetUp : Expected: 1", "at Game.ShopTests.SetUp () [0x00000] in A.cs:1");

            Assert.That(failures.Failed, Is.EqualTo(new[] { "T.Threw", "T.Both", "T.Both" }));
            Assert.That(failures.FailedByCheck, Is.EqualTo(new[] { "T.Both" }));

            failures.Clear();

            Assert.That(failures.FailedByCheck, Is.Empty);
        }

        /// <summary>
        /// A single error that was logged for another reason can fail a test, whose message says so, also when it came in a setup or a
        /// teardown.
        /// </summary>
        [TestCase("Failed", "")]
        [TestCase("Failed(Parent)", "OneTimeSetUp: ")]
        [TestCase("Failed", "SetUp : ")]
        [TestCase("Failed", "BeforeTest : ")]
        [TestCase("Failed", "TearDown : ")]
        [TestCase("Failed", "AfterTest : ")]
        public void CanBeOfAnotherMutant_LoggedErrors_IsTrue(string resultState, string prefix)
        {
            RunFailures failures = new RunFailures(Source);

            failures.Add("T.A", resultState, prefix + LoggedError, null);
            failures.Add("T.B", "Failed", LoggedError, null);

            Assert.That(failures.CanBeOfAnotherMutant, Is.True);
        }

        /// <summary>
        /// One error hardly ever fails more than one test, so it is the mutant when many failed. The tests of a fixture whose one-time setup
        /// failed are different: one error stops them all.
        /// </summary>
        [TestCase("Failed", "", 3, true)]
        [TestCase("Failed", "", 4, false)]
        [TestCase("Failed", "SetUp : ", 4, false)]
        [TestCase("Failed(Parent)", "OneTimeSetUp: ", 100, true)]
        public void CanBeOfAnotherMutant_ManyTests_DependsOnWhereTheErrorCame(string resultState, string prefix, int count, bool expected)
        {
            RunFailures failures = new RunFailures(Source);

            for (int i = 0; i < count; i++)
            {
                failures.Add("T.A" + i, resultState, prefix + LoggedError, null);
            }

            Assert.That(failures.CanBeOfAnotherMutant, Is.EqualTo(expected));
        }

        /// <summary>
        /// One test that failed for anything else is enough to know that it was the mutant.
        /// </summary>
        [TestCase("Failed", "Expected: \"Unhandled log message: no\"")]
        [TestCase("Failed:Error", "System.Exception : no")]
        [TestCase("Failed(Parent)", "OneTimeSetUp: Expected: 1")]
        [TestCase("Failed", null)]
        public void CanBeOfAnotherMutant_AnotherFailure_IsFalse(string resultState, string message)
        {
            RunFailures failures = new RunFailures(Source);
            Assert.That(failures.CanBeOfAnotherMutant, Is.False, "without any failure");

            failures.Add("T.A", resultState, message, null);
            failures.Add("T.B", "Failed", LoggedError, null);

            Assert.That(failures.CanBeOfAnotherMutant, Is.False);

            failures.Clear();
            failures.Add("T.B", "Failed", LoggedError, null);

            Assert.That(failures.CanBeOfAnotherMutant, Is.True, "in the next run");
        }
    }
}
