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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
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
            TestReach reach = recorder.Finish(new[] { "A.First", "A.Second", "B.Only" }, NoFailures, Reached());

            Assert.That(reach.SelectFor(0).Names, Is.EqualTo(new[] { "A.First", "A.Second" }));
            Assert.That(reach.SelectFor(1).Names, Is.EqualTo(new[] { "A.First", "A.Second" }));
            Assert.That(reach.SelectFor(2).Names, Is.EqualTo(new[] { "B.Only" }));
        }

        /// <summary>
        /// What runs between two fixtures counts for the suite around them, and what runs before or after all the suites
        /// counts for every test.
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
            TestReach reach = recorder.Finish(new[] { "A.Only", "B.Only" }, NoFailures, Reached(2));

            foreach (int everywhere in new[] { 0, 2 })
            {
                Assert.That(reach.SelectFor(everywhere).Names, Is.EqualTo(new[] { "A.Only", "B.Only" }));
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
            TestReach reach = recorder.Finish(new[] { "A.Only" }, NoFailures, Reached(2));

            Assert.That(new[] { 0, 1, 2 }.Select(id => reach.SelectFor(id).Count), Is.EqualTo(new[] { 0, 1, 0 }));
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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A", Reached(0));
            Run(recorder, "T.A", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A", "T.B" }, NoFailures, Reached());

            TestSelection selection = reach.SelectFor(0);

            Assert.That(selection.Names, Is.EqualTo(new[] { "T.A" }));
            Assert.That(selection.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// A test that failed without mutants says nothing about a mutant, so it never runs again.
        /// </summary>
        [Test]
        public void SelectFor_TestFailedWithoutMutants_IsLeftOut()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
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
            ReachRecorder recorder = new ReachRecorder(MutantCount, true);
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.A(1)", Reached(0));
            Run(recorder, "T.B", Reached());
            TestReach reach = recorder.Finish(new[] { "T.A(1)", "T.A(1)", "T.B" }, new[] { "T.A(1)" }, Reached());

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
            TestReach reach = recorder.Finish(new[] { "F.A", "F.B" }, NoFailures, Reached());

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
            TestReach reach = recorder.Finish(new[] { "F(1).A" }, NoFailures, Reached());

            Assert.That(reach.FixtureOf("F(1).A"), Is.EqualTo("F"));
        }

        /// <summary>
        /// The framework lets a frame pass between the start of a suite and its setup. What runs in that frame, such as an object that
        /// another test has left in the scene, comes from none of the tests in the suite.
        /// </summary>
        [Test]
        public void StepStarted_AfterASuiteStarted_CountsWhatRanSinceForNoTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            bool[] marks = recorder.StepStarted(Reached(1), Reached(0));
            recorder.TestStarted(marks);
            recorder.TestFinished("F.A", Reached(2));
            recorder.SuiteFinished("F", new[] { "F.A" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 1, 2 }));
        }

        /// <summary>
        /// A test that waits for frames runs code in them that no step of the framework calls, such as the rest of an async method.
        /// </summary>
        [Test]
        public void StepStarted_DuringATest_CountsWhatRanSinceForTheTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.TestStarted(Reached());
            bool[] marks = recorder.StepStarted(Reached(0), Reached(1));
            recorder.TestFinished("F.A", marks);
            Run(recorder, "F.B", Reached());
            TestReach reach = recorder.Finish(new[] { "F.A", "F.B" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(reach.MutantsOf("F.B"), Is.Empty);
        }

        /// <summary>
        /// What ran before while no test did goes on during the tests that wait for frames, and still comes from none of them.
        /// </summary>
        [Test]
        public void StepStarted_DuringATest_LeavesOutWhatRanBeforeWithoutATest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.TestStarted(recorder.StepStarted(Reached(), Reached(0)));
            bool[] marks = recorder.StepStarted(Reached(), Reached(0, 1));
            recorder.TestFinished("F.A", marks);
            recorder.SuiteFinished("F", new[] { "F.A" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>
        /// A test can also call the code itself that runs all the time without it.
        /// </summary>
        [Test]
        public void StepStarted_StepRanWhatRunsWithoutATestToo_CountsForTheTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.TestStarted(recorder.StepStarted(Reached(), Reached(0, 1)));
            bool[] marks = recorder.StepStarted(Reached(0), Reached(0, 1));
            recorder.TestFinished("F.A", marks);
            recorder.SuiteFinished("F", new[] { "F.A" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// Only the first frame after the start of a suite passes without its setup. A setup that waits for frames runs in the later ones.
        /// </summary>
        [Test]
        public void StepStarted_DuringTheSetupOfASuite_CountsWhatRanSinceForItsTests()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            bool[] marks = recorder.StepStarted(Reached(), Reached(0));
            marks = recorder.StepStarted(marks, Reached(0, 1));
            recorder.TestStarted(marks);
            recorder.TestFinished("F.A", Reached());
            recorder.SuiteFinished("F", new[] { "F.A" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsAround("F.A"), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>
        /// A suite whose tests have run is not one that has only been started, whatever comes next.
        /// </summary>
        [Test]
        public void StepStarted_AfterATest_CountsWhatRanSinceForTheFixture()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            Run(recorder, "F.A", Reached());
            bool[] marks = recorder.StepStarted(Reached(), Reached(0));
            recorder.SuiteFinished("F", new[] { "F.A" }, false, marks);
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsAround("F.A"), Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// A suite that ends at once, because its tests are ignored, leaves the one around it running, whose teardown can wait for frames.
        /// </summary>
        [Test]
        public void StepStarted_AfterASuiteFinished_CountsWhatRanSinceForTheSuiteAround()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            Run(recorder, "F.A", Reached());
            recorder.SuiteStarted(Reached());
            recorder.SuiteFinished("F.Ignored", new string[] { }, false, Reached());
            bool[] marks = recorder.StepStarted(Reached(), Reached(0));
            recorder.SuiteFinished("F", new[] { "F.A" }, false, marks);
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsAround("F.A"), Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// Many libraries go on with an async method in a handler of the Editor's update, so what the handlers run while a test waits can be
        /// the code that it waits for.
        /// </summary>
        [Test]
        public void HandlersRan_DuringATest_CountsForTheTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.TestStarted(Reached());
            recorder.HandlersRan(Reached(1));
            recorder.TestFinished("F.A", Reached(0));
            Run(recorder, "F.B", Reached());
            TestReach reach = recorder.Finish(new[] { "F.A", "F.B" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(reach.MutantsOf("F.B"), Is.Empty);
        }

        /// <summary>
        /// The handlers have their turn between two tests too, where no test waits for them.
        /// </summary>
        [Test]
        public void HandlersRan_BetweenTests_CountsForNoTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            Run(recorder, "F.A", Reached());
            recorder.HandlersRan(Reached(0));
            Run(recorder, "F.B", Reached());
            recorder.HandlersRan(Reached(1));
            recorder.SuiteFinished("F", new[] { "F.A", "F.B" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A", "F.B" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.Empty);
            Assert.That(reach.MutantsOf("F.B"), Is.Empty);
        }

        /// <summary>
        /// What a handler runs after the start of a suite too, when no test can have asked for it, comes from none of the tests that wait
        /// for frames.
        /// </summary>
        [Test]
        public void HandlersRan_WhatRunsWithoutATestToo_CountsForNoTest()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.SuiteStarted(Reached());
            recorder.HandlersRan(Reached(0));
            recorder.TestStarted(recorder.StepStarted(Reached(), Reached()));
            recorder.HandlersRan(Reached(0, 1));
            recorder.TestFinished("F.A", Reached());
            recorder.SuiteFinished("F", new[] { "F.A" }, false, Reached());
            TestReach reach = recorder.Finish(new[] { "F.A" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.A"), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>
        /// What is known to run without any test counts for none that waits for frames, in the handlers or elsewhere. A test that calls the
        /// code itself still reaches it.
        /// </summary>
        [Test]
        public void RanWithoutTests_CountsOnlyForATestThatCallsIt()
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            recorder.RanWithoutTests(Reached(0, 1));
            recorder.TestStarted(Reached());
            recorder.HandlersRan(Reached(0, 2));
            recorder.TestFinished("F.Waits", recorder.StepStarted(Reached(), Reached(1)));
            recorder.TestStarted(Reached());
            recorder.HandlersRan(Reached(0));
            recorder.TestFinished("F.Calls", Reached(0));
            TestReach reach = recorder.Finish(new[] { "F.Waits", "F.Calls" }, NoFailures, Reached());

            Assert.That(reach.MutantsOf("F.Waits"), Is.EqualTo(new[] { 2 }));
            Assert.That(reach.MutantsOf("F.Calls"), Is.EqualTo(new[] { 0 }));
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
