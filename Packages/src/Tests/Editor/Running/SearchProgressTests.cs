using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Running
{
    public class SearchProgressTests
    {
        /// <summary>
        /// The result of a test is joined with the others of its mutant, and the next Editor knows that the test has met the mutant.
        /// </summary>
        [Test]
        public void Add_ResultOfATest_IsKeptForTheNextEditor()
        {
            SessionState state = State("T.A", "T.B");

            SearchProgress.Add(state, new[] { ("T.A", Passed(3)), ("T.A", Passed(4)), ("T.B", Passed(3)) });

            Assert.That(state.results.Select(result => (result.id, result.total)), Is.EqualTo(new[] { (3, 2), (4, 1) }));
            Assert.That(state.tests.Select(test => test.tried), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(state.met.Select(met => met.test + ":" + string.Join(",", met.mutants)), Is.EqualTo(new[] { "0:3,4", "1:3" }));
            Assert.That(state.recorded, Is.EqualTo(3));
            Assert.That(state.stopped, Is.Empty);
        }

        /// <summary>
        /// A mutant that had to be stopped is remembered apart from its result, because another test can have detected it before. The test
        /// did not get to its end, so it was not tried with it.
        /// </summary>
        [Test]
        public void Add_StoppedMutant_IsRememberedAsStopped()
        {
            SessionState state = State("T.A", "T.B");
            MutantResultData stopped = new MutantResultData { id = 3, outcome = RunnerOutcome.TimeoutRunDeadline, lastStartedTest = "T.B" };

            SearchProgress.Add(state, new[] { ("T.A", CheckFailed(3, "T.A")), ("T.B", stopped) });

            Assert.That(state.stopped, Is.EqualTo(new[] { 3 }));
            Assert.That(state.results.Single().outcome, Is.EqualTo(RunnerOutcome.Killed));
            Assert.That(state.tests[1].tried, Is.EqualTo(0));
            Assert.That(state.met.Single().test, Is.EqualTo(1), "a test that is done does not need its mutants any more");
        }

        /// <summary>
        /// A mutant that a setup stopped the test with is met but not tried, and one that did something wrong while no test ran belongs to
        /// no test.
        /// </summary>
        [Test]
        public void Add_WithoutARunningTest_CountsForNoTest()
        {
            SessionState state = State("T.A");
            MutantResultData inSetUp = new MutantResultData { id = 3, outcome = RunnerOutcome.Killed, stoppedBySetUp = 1, total = 1, passed = 0 };

            SearchProgress.Add(state, new[] { ("T.A", inSetUp), ("", new MutantResultData { id = 4, outcome = RunnerOutcome.Crash }) });

            Assert.That(state.tests[0].tried, Is.EqualTo(0));
            Assert.That(state.met.Single().mutants, Is.EqualTo(new[] { 3 }));
            Assert.That(state.stopped, Is.EqualTo(new[] { 4 }));
            Assert.That(state.recorded, Is.EqualTo(2));
        }

        /// <summary>
        /// A test that failed without a mutant after others is only doubtful, because one of them can have caused it. One that fails
        /// before any mutant has run cannot run without the other tests, and is left out like one that fails with them.
        /// </summary>
        [Test]
        public void AddFailedWithoutMutants_LeavesOutOnlyThoseThatNoMutantCanHaveFailed()
        {
            SessionState state = State("T.A", "T.B");

            SearchProgress.AddFailedWithoutMutants(state, new[] { "T.B" }, true);
            List<int> doubtful = state.doubtful;
            bool leftOutEarly = state.tests[1].failedWithoutMutants;
            SearchProgress.AddFailedWithoutMutants(state, new[] { "T.B" }, false);

            Assert.That(doubtful, Is.EqualTo(new[] { 1 }));
            Assert.That(leftOutEarly, Is.False);
            Assert.That(state.tests.Select(test => test.failedWithoutMutants), Is.EqualTo(new[] { false, true }));
            Assert.That(state.doubtful, Is.Empty);
        }

        private static SessionState State(params string[] names)
        {
            return new SessionState { tests = names.Select(name => new TestRecordData { fullName = name, reached = 10 }).ToList() };
        }

        private static MutantResultData Passed(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Survived, total = 1, passed = 1 };
        }

        private static MutantResultData CheckFailed(int id, string test)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, failedTests = new[] { test }, failedByCheck = new[] { test }, total = 1, passed = 0 };
        }
    }
}
