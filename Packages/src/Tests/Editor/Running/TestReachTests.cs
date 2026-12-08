using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class TestReachTests
    {
        private const int MutantCount = 3;

        private static readonly string[] NoFailures = { };

        /// <summary>
        /// A mutant runs with the tests that reached it and no others.
        /// </summary>
        [Test]
        public void SelectFor_ReachedByTests_SelectsThoseTests()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            Run(recorder, "T.A", Reached(0, 1));
            Run(recorder, "T.B", Reached(1));
            Run(recorder, "T.C", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B", "T.C" }, NoFailures, Reached());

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
            Run(recorder, "T.A", Reached(0));
            TestReach reach = recorder.Finish(new[] { "T.A" }, NoFailures, Reached());

            Assert.That(reach.SelectFor(2).Count, Is.EqualTo(0));
        }

        /// <summary>
        /// What runs between the tests of a fixture, such as its one-time setup and teardown, can decide the result of any of
        /// its tests, so a mutant there runs with all of them, but not with the tests of other fixtures.
        /// </summary>
        [Test]
        public void SelectFor_ReachedBetweenTheTestsOfAFixture_SelectsItsTests()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached());
            recorder.TestStarted(Reached(0));
            recorder.TestFinished("A.First", Reached());
            Run(recorder, "A.Second", Reached());
            recorder.SuiteFinished(new[] { "A.First", "A.Second" }, Reached(1));
            recorder.SuiteStarted(Reached());
            Run(recorder, "B.Only", Reached(2));
            recorder.SuiteFinished(new[] { "B.Only" }, Reached());
            recorder.SuiteFinished(new[] { "A.First", "A.Second", "B.Only" }, Reached());
            TestReach reach = recorder.Finish(new[] { "A.First", "A.Second", "B.Only" }, NoFailures, Reached());

            Assert.That(reach.SelectFor(0).Names, Is.EqualTo(new[] { "A.First", "A.Second" }));
            Assert.That(reach.SelectFor(1).Names, Is.EqualTo(new[] { "A.First", "A.Second" }));
            Assert.That(reach.SelectFor(2).Names, Is.EqualTo(new[] { "B.Only" }));
        }

        /// <summary>
        /// What runs between two fixtures counts for the suite around them, and what runs before or after all the suites
        /// counts for every test. All the tests are selected without naming them.
        /// </summary>
        [Test]
        public void SelectFor_ReachedOutsideFixtures_SelectsTheTestsAround()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            recorder.SuiteStarted(Reached(0));
            recorder.SuiteStarted(Reached(1));
            Run(recorder, "A.Only", Reached());
            recorder.SuiteFinished(new[] { "A.Only" }, Reached());
            recorder.SuiteFinished(new[] { "A.Only" }, Reached());
            recorder.SuiteStarted(Reached());
            Run(recorder, "B.Only", Reached());
            recorder.SuiteFinished(new[] { "B.Only" }, Reached());
            TestReach reach = recorder.Finish(new[] { "A.Only", "B.Only" }, NoFailures, Reached(2));

            foreach (int everywhere in new[] { 0, 2 })
            {
                Assert.That(reach.SelectFor(everywhere).Names, Is.Empty);
                Assert.That(reach.SelectFor(everywhere).Count, Is.EqualTo(2));
            }

            Assert.That(reach.SelectFor(1).Names, Is.EqualTo(new[] { "A.Only" }));
        }

        /// <summary>
        /// Tests with the same full name, such as two equal test cases, can only be run together, so one that reached the
        /// mutant brings the others with it and the number of tests to expect counts them all.
        /// </summary>
        [Test]
        public void SelectFor_TestsWithTheSameName_AreSelectedTogether()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.A(1)", Reached(1));
            Run(recorder, "T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" }, NoFailures, Reached());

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
            Run(recorder, "T.A", Reached(0));
            Run(recorder, "T.A", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B" }, NoFailures, Reached());

            TestSelection selection = reach.SelectFor(0);

            Assert.That(selection.Names, Is.EqualTo(new[] { "T.A" }));
            Assert.That(selection.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// A test that failed without mutants says nothing about a mutant, so it never runs again. The tests that are left have
        /// to be named even when a mutant runs with all of them, because a run without names would bring the failed one back.
        /// </summary>
        [Test]
        public void SelectFor_TestFailedWithoutMutants_IsLeftOut()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            Run(recorder, "T.A", Reached(0));
            Run(recorder, "T.B", Reached(0));
            Run(recorder, "T.Failed", Reached(0, 1));
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B", "T.Failed" }, new[] { "T.Failed" }, Reached());

            Assert.That(reach.SelectFor(0).Names, Is.EqualTo(new[] { "T.A", "T.B" }));
            Assert.That(reach.SelectFor(0).Count, Is.EqualTo(2));
            Assert.That(reach.SelectFor(1).Count, Is.EqualTo(0));
        }

        /// <summary>
        /// Tests with the same full name can only be run together, so one that failed takes the others with it.
        /// </summary>
        [Test]
        public void SelectFor_OneOfTheTestsWithAName_LeavesAllOfThemOut()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" }, new[] { "T.A(1)" }, Reached());

            Assert.That(reach.SelectFor(0).Count, Is.EqualTo(0));
        }

        private static void Run(ReachRecorder recorder, string name, bool[] inside)
        {
            recorder.TestStarted(Reached());
            recorder.TestFinished(name, inside);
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
