using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class RunFailuresTests
    {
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
    }
}
