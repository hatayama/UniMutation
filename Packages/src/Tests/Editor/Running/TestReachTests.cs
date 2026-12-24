using System.Linq;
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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0, 1));
            Run(recorder, "T.B", Reached(1));
            Run(recorder, "T.C", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B", "T.C" }, NoFailures, true, Reached());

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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0));
            TestReach reach = recorder.Finish(new[] { "T.A" }, NoFailures, true, Reached());

            Assert.That(reach.SelectFor(2).Count, Is.EqualTo(0));
        }

        /// <summary>
        /// What runs between the tests of a fixture, such as its one-time setup and teardown, can decide the result of any of
        /// its tests, so a mutant there runs with all of them, but not with the tests of other fixtures.
        /// </summary>
        [Test]
        public void SelectFor_ReachedBetweenTheTestsOfAFixture_SelectsItsTests()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached());
            recorder.TestStarted(Reached(0));
            recorder.TestFinished("A.First", Reached());
            Run(recorder, "A.Second", Reached());
            recorder.SuiteFinished("Suite", new[] { "A.First", "A.Second" }, false, Reached(1));
            recorder.SuiteStarted(Reached());
            Run(recorder, "B.Only", Reached(2));
            recorder.SuiteFinished("Suite", new[] { "B.Only" }, false, Reached());
            recorder.SuiteFinished("Suite", new[] { "A.First", "A.Second", "B.Only" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "A.First", "A.Second", "B.Only" }, NoFailures, true, Reached());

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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            recorder.SuiteStarted(Reached(0));
            recorder.SuiteStarted(Reached(1));
            Run(recorder, "A.Only", Reached());
            recorder.SuiteFinished("Suite", new[] { "A.Only" }, false, Reached());
            recorder.SuiteFinished("Suite", new[] { "A.Only" }, false, Reached());
            recorder.SuiteStarted(Reached());
            Run(recorder, "B.Only", Reached());
            recorder.SuiteFinished("Suite", new[] { "B.Only" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "A.Only", "B.Only" }, NoFailures, true, Reached(2));

            foreach (int everywhere in new[] { 0, 2 })
            {
                Assert.That(reach.SelectFor(everywhere).Names, Is.Empty);
                Assert.That(reach.SelectFor(everywhere).Count, Is.EqualTo(2));
            }

            Assert.That(reach.SelectFor(1).Names, Is.EqualTo(new[] { "A.Only" }));
        }

        /// <summary>
        /// A recorder that leaves shared setups out keeps the one-time setup of a fixture, but not what runs around several
        /// fixtures.
        /// </summary>
        [Test]
        public void SelectFor_WithoutSharedSuites_LeavesOutWhatRunsAroundFixtures()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached(0));
            Run(recorder, "A.Only", Reached());
            recorder.SuiteFinished("Suite", new[] { "A.Only" }, false, Reached(1));
            recorder.SuiteFinished("Suite", new[] { "A.Only" }, true, Reached(0));
            TestReach reach = recorder.Finish(new[] { "A.Only" }, NoFailures, true, Reached(2));

            Assert.That(new[] { 0, 1, 2 }.Select(id => reach.SelectFor(id).Count), Is.EqualTo(new[] { 0, 1, 0 }));
        }

        /// <summary>
        /// When only some of the tests ran, a mutant that all of them reach has to name them, because a run without names would
        /// bring the others back.
        /// </summary>
        [Test]
        public void SelectFor_OnlySomeTestsRan_NamesThem()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0));
            TestReach reach = recorder.Finish(new[] { "T.A" }, NoFailures, false, Reached());

            Assert.That(reach.SelectFor(0).Names, Is.EqualTo(new[] { "T.A" }));
        }

        /// <summary>
        /// Tests with the same full name, such as two equal test cases, can only be run together, so one that reached the
        /// mutant brings the others with it and the number of tests to expect counts them all.
        /// </summary>
        [Test]
        public void SelectFor_TestsWithTheSameName_AreSelectedTogether()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.A(1)", Reached(1));
            Run(recorder, "T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" }, NoFailures, true, Reached());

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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0));
            Run(recorder, "T.A", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B" }, NoFailures, true, Reached());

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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0));
            Run(recorder, "T.B", Reached(0));
            Run(recorder, "T.Failed", Reached(0, 1));
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B", "T.Failed" }, new[] { "T.Failed" }, true, Reached());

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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" }, new[] { "T.A(1)" }, true, Reached());

            Assert.That(reach.SelectFor(0).Count, Is.EqualTo(0));
        }

        /// <summary>
        /// A mutant that only the tests run can be switched on for one of them. One that the one-time setup of their fixture runs, also
        /// when a test runs it too, has to be on for the whole fixture. What runs around several fixtures is left out.
        /// </summary>
        [Test]
        public void MutantsAround_AreThoseOfTheSetupsOfTheFixture()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached(2));
            recorder.TestStarted(Reached(0));
            recorder.TestFinished("F.A", Reached(0, 1));
            Run(recorder, "F.B", Reached());
            recorder.SuiteFinished("F", new[] { "F.A", "F.B" }, false, Reached());
            recorder.SuiteFinished("Namespace", new[] { "F.A", "F.B" }, true, Reached(2));
            TestReach reach = recorder.Finish(new[] { "F.A", "F.B" }, NoFailures, true, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(reach.MutantsAround("F.A"), Is.EqualTo(new[] { 0 }));
            Assert.That(reach.MutantsOf("F.B"), Is.EqualTo(new[] { 0 }));
            Assert.That(reach.MutantsAround("F.B"), Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// The suite of a fixture is the outermost one that holds only its tests: a fixture with arguments has a suite around those
        /// for each of them.
        /// </summary>
        [Test]
        public void FixtureOf_IsTheOutermostSuiteOfTheFixture()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached());
            recorder.SuiteStarted(Reached());
            Run(recorder, "F(1).A", Reached(0));
            recorder.SuiteFinished("F(1)", new[] { "F(1).A" }, false, Reached());
            recorder.SuiteFinished("F", new[] { "F(1).A" }, false, Reached());
            recorder.SuiteFinished("Namespace", new[] { "F(1).A" }, true, Reached());
            TestReach reach = recorder.Finish(new[] { "F(1).A" }, NoFailures, true, Reached());

            Assert.That(reach.FixtureOf("F(1).A"), Is.EqualTo("F"));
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
