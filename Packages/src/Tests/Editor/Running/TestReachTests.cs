using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class TestReachTests
    {
        private const int MutantCount = 3;

        /// <summary>
        /// A mutant runs with the tests that reached it and no others.
        /// </summary>
        [Test]
        public void SelectFor_ReachedByATest_SelectsThatTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.AddTest("T.A", Reached(0, 1));
            recorder.AddTest("T.B", Reached(1));
            recorder.AddTest("T.C", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B", "T.C" });

            TestSelection first = reach.SelectFor(0);
            TestSelection second = reach.SelectFor(1);

            Assert.That(first.Names, Is.EqualTo(new[] { "T.A" }));
            Assert.That(first.Count, Is.EqualTo(1));
            Assert.That(second.Names, Is.EqualTo(new[] { "T.A", "T.B" }));
            Assert.That(second.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// A mutant nothing reached has no tests to run.
        /// </summary>
        [Test]
        public void SelectFor_ReachedByNothing_SelectsNoTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.AddTest("T.A", Reached(0));
            TestReach reach = recorder.Finish(new[] { "T.A" });

            TestSelection selection = reach.SelectFor(2);

            Assert.That(selection.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// Code that ran between the tests, such as a one-time setup, can decide the result of any test, so its mutants run
        /// with all of them even when a single test also reached them.
        /// </summary>
        [Test]
        public void SelectFor_ReachedOutsideTests_SelectsAllTests()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.AddOutsideTests(Reached(1));
            recorder.AddTest("T.A", Reached(1));
            recorder.AddOutsideTests(Reached(2));
            recorder.AddTest("T.B", Reached(0));
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B" });

            Assert.That(reach.SelectFor(1).Names, Is.Empty);
            Assert.That(reach.SelectFor(1).Count, Is.EqualTo(2));
            Assert.That(reach.SelectFor(2).Names, Is.Empty);
            Assert.That(reach.SelectFor(2).Count, Is.EqualTo(2));
            Assert.That(reach.SelectFor(0).Names, Is.EqualTo(new[] { "T.B" }));
        }

        /// <summary>
        /// Tests with the same full name, such as two equal test cases, can only be run together, so one that reached the
        /// mutant brings the others with it and the number of tests to expect counts them all.
        /// </summary>
        [Test]
        public void SelectFor_TestsWithTheSameName_AreSelectedTogether()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.AddTest("T.A(1)", Reached(0));
            recorder.AddTest("T.A(1)", Reached(1));
            recorder.AddTest("T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" });

            TestSelection selection = reach.SelectFor(0);

            Assert.That(selection.Names, Is.EqualTo(new[] { "T.A(1)" }));
            Assert.That(selection.Count, Is.EqualTo(2));
            Assert.That(reach.SelectFor(1).Count, Is.EqualTo(2));
        }

        /// <summary>
        /// A test the framework reports more than once, as it does for a repeated test, still counts as the one test that
        /// the results of the run list.
        /// </summary>
        [Test]
        public void SelectFor_TestReportedTwice_CountsTheTestsOfTheResults()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.AddTest("T.A", Reached(0));
            recorder.AddTest("T.A", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B" });

            TestSelection selection = reach.SelectFor(0);

            Assert.That(selection.Names, Is.EqualTo(new[] { "T.A" }));
            Assert.That(selection.Count, Is.EqualTo(1));
        }

        private static bool[] Reached(params int[] ids)
        {
            bool[] reached = new bool[MutantCount];
            foreach (int id in ids)
            {
                reached[id] = true;
            }

            return reached;
        }
    }
}
