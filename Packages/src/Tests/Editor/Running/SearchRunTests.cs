using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Running
{
    /// <summary>
    /// Runs a search over three tests of a fixture F, each of which reaches two mutants of its own: F.A 0 and 1, F.B 2 and 3, F.C 4 and 5.
    /// </summary>
    public class SearchRunTests
    {
        private static readonly string[] Names = { "F.A", "F.B", "F.C" };
        private static readonly FailureSource Source = new FailureSource(Array.Empty<string>(), Array.Empty<string>());

        // Marks by id the mutants that the running code passes, as the switch in the targets does.
        private readonly bool[] passed = new bool[6];

        [SetUp]
        public void SetUp()
        {
            Array.Clear(passed, 0, passed.Length);
        }

        /// <summary>
        /// Each test has its mutant on while it runs, and what the framework says at the end counts.
        /// </summary>
        [Test]
        public void Complete_KeepsTheResultOfEachTest()
        {
            SessionState state = State();
            SearchRun run = Run(state);

            string[] names = run.StartRoundOrNull();
            List<int> active = names.Select(name => Pass(run, name)).ToList();
            run.Complete(names.Select(Passed));

            Assert.That(names, Is.EquivalentTo(Names));
            Assert.That(active, Is.EquivalentTo(new[] { 0, 2, 4 }));
            Assert.That(run.ActiveId, Is.EqualTo(SearchRound.NoMutant));
            Assert.That(state.results.Select(result => (result.id, result.outcome)), Is.EquivalentTo(new[]
            {
                (0, RunnerOutcome.Survived), (2, RunnerOutcome.Survived), (4, RunnerOutcome.Survived),
            }));
            Assert.That(state.tests.Select(test => test.tried), Is.EqualTo(new[] { 1, 1, 1 }));
        }

        /// <summary>
        /// A round that ran to its end has a result of every test in it, also of every case that shares the name of another one. A test
        /// that did not run would otherwise look like one that notices nothing.
        /// </summary>
        [TestCase("F.A", "F.C")]
        [TestCase("F.A", "F.B", "F.C")]
        public void Complete_WithoutTheResultOfATest_Throws(params string[] ended)
        {
            SearchRun run = RunWithCases(State(), Names.Append("F.B").ToArray(), new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 });
            run.StartRoundOrNull();

            FatalSessionException exception = Assert.Throws<FatalSessionException>(() => run.Complete(ended.Select(Passed)));

            Assert.That(exception.Message, Does.Contain("F.B"));
        }

        /// <summary>
        /// The framework reports a test that it repeats each time, and only its result at the end counts.
        /// </summary>
        [Test]
        public void Complete_TestThatPassedAtTheEnd_Survived()
        {
            SessionState state = State();
            SearchRun run = Run(state);

            run.StartRoundOrNull();
            run.TestStarted("F.A");
            passed[run.ActiveId] = true;
            run.TestFinished(Failed("F.A"), null, null);
            run.Complete(Names.Select(Passed));

            Assert.That(state.results.Select(result => (result.id, result.outcome)), Does.Contain((0, RunnerOutcome.Survived)));
        }

        /// <summary>
        /// What earlier Editors found out decides about the first round: the mutant that the checks of other tests noticed comes first, and
        /// one that had to be stopped does not come back, also when its result is that a test detected it before.
        /// </summary>
        [TestCase(false, 1)]
        [TestCase(true, 0)]
        public void StartRound_GoesOnFromTheEarlierResults(bool wasStopped, int expected)
        {
            SessionState state = State();
            state.results.Add(new MutantResultData
            {
                id = 1, outcome = RunnerOutcome.Killed, total = 1, failedTests = new[] { "F.Other" }, failedByCheck = new[] { "F.Other" },
            });
            state.stopped.AddRange(wasStopped ? new[] { 1 } : Array.Empty<int>());
            SearchRun run = Run(state);

            run.StartRoundOrNull();
            run.TestStarted("F.A");

            Assert.That(run.ActiveId, Is.EqualTo(expected));
        }

        /// <summary>
        /// A test that failed without a check in an earlier Editor meets the mutant once more in this one, unless it has done so already.
        /// </summary>
        [TestCase("", true)]
        [TestCase(RunnerOutcome.Killed, false)]
        [TestCase(RunnerOutcome.Survived, false)]
        public void StartRound_FailedWithoutACheckInAnEarlierEditor_MeetsTheMutantAgain(string secondOutcome, bool expected)
        {
            SessionState state = State();
            state.tests[0].tried = 2;
            state.met.Add(new MetMutantsData { test = 0, mutants = new[] { 0, 1 } });
            string[] outcomes = secondOutcome == "" ? new[] { RunnerOutcome.Killed } : new[] { RunnerOutcome.Killed, secondOutcome };
            state.results.AddRange(outcomes.Select(outcome => new MutantResultData { id = 1, outcome = outcome, total = 1, lastStartedTest = "F.A" }));
            state.results.Add(new MutantResultData { id = 0, outcome = RunnerOutcome.Survived, total = 1, passed = 1, lastStartedTest = "F.A" });
            SearchRun run = Run(state);

            string[] names = run.StartRoundOrNull();
            run.TestStarted("F.A");

            Assert.That(names.Contains("F.A"), Is.EqualTo(expected));
            Assert.That(run.ActiveId == 1, Is.EqualTo(expected));
        }

        /// <summary>
        /// When a round is stopped in a test, its mutant is recorded and does not come back. The test before keeps its result, and the one
        /// after runs again with the same mutant, once the stopped test has passed without one.
        /// </summary>
        [Test]
        public void Stop_InATest_KeepsTheOthers()
        {
            SessionState state = State();
            SearchRun run = Run(state);

            run.StartRoundOrNull();
            Pass(run, "F.A");
            run.TestStarted("F.B");
            run.Stop(RunnerOutcome.TimeoutRunDeadline, "too long");
            string[] alone = run.StartRoundOrNull();
            int activeAlone = Pass(run, "F.B");
            run.Complete(alone.Select(Passed));
            string[] next = run.StartRoundOrNull();
            run.TestStarted("F.C");

            Assert.That(state.results.Select(result => (result.id, result.outcome, result.lastStartedTest)), Is.EqualTo(new[]
            {
                (0, RunnerOutcome.Survived, "F.A"), (2, RunnerOutcome.TimeoutRunDeadline, "F.B"),
            }));
            Assert.That(state.stopped, Is.EqualTo(new[] { 2 }));
            Assert.That(run.NeedsNewEditor, Is.False);
            Assert.That(alone, Is.EqualTo(new[] { "F.B" }));
            Assert.That(activeAlone, Is.EqualTo(SearchRound.NoMutant));
            Assert.That(next, Is.EquivalentTo(Names));
            Assert.That(run.ActiveId, Is.EqualTo(4));
        }

        /// <summary>
        /// The cases of a test can share its name. When a round is stopped before the last of them has ended, the others say nothing
        /// about the test yet.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Stop_BeforeTheLastCaseOfATest_LeavesTheOthersOut(bool isInTheLastCase)
        {
            SessionState state = State();
            SearchRun run = RunWithCases(state, Names.Append("F.A").ToArray(), new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 });

            run.StartRoundOrNull();
            Pass(run, "F.A");
            if (isInTheLastCase)
            {
                run.TestStarted("F.A");
            }

            run.Stop(RunnerOutcome.TimeoutRunDeadline, "too long");

            Assert.That(state.results.Select(result => (result.id, result.outcome)), Is.EqualTo(new[] { (0, RunnerOutcome.TimeoutRunDeadline) }));
            Assert.That(state.tests[0].tried, Is.EqualTo(0));
        }

        /// <summary>
        /// When a round is stopped between two tests, the mutant of the test before is to blame, but the test keeps its own result.
        /// </summary>
        [Test]
        public void Stop_BetweenTests_BlamesTheMutantBefore()
        {
            SessionState state = State();
            SearchRun run = Run(state);

            run.StartRoundOrNull();
            Pass(run, "F.A");
            run.Stop(RunnerOutcome.LogFlood, "too many");

            Assert.That(state.results.Select(result => (result.id, result.outcome)), Is.EqualTo(new[]
            {
                (0, RunnerOutcome.Survived), (0, RunnerOutcome.LogFlood),
            }));
            Assert.That(state.stopped, Is.EqualTo(new[] { 0 }));
            Assert.That(state.tests[0].tried, Is.EqualTo(1));
            Assert.That(run.NeedsNewEditor, Is.False);
        }

        /// <summary>
        /// A mutant that did something wrong between two tests does not run with the other tests that reach it.
        /// </summary>
        [Test]
        public void Stop_BetweenTests_LeavesTheMutantOut()
        {
            SearchRun run = RunWith(State(), new[] { 0 }, new[] { 0 }, new int[0]);

            string[] names = run.StartRoundOrNull();
            Pass(run, "F.A");
            run.Stop(RunnerOutcome.LogFlood, "too many");

            Assert.That(names, Is.EqualTo(new[] { "F.A" }));
            Assert.That(run.StartRoundOrNull(), Is.Null);
        }

        /// <summary>
        /// Nothing of a dropped round is kept, whether it had mutants or not, and the next one has the same tests with the same mutants.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Drop_NextRoundIsTheSame(bool hasMutants)
        {
            SessionState state = State();
            SearchRun run = Run(state);
            if (!hasMutants)
            {
                Fail(run, run.StartRoundOrNull());
            }

            string[] names = run.StartRoundOrNull();
            List<int> active = names.Select(name => Pass(run, name)).ToList();
            run.TestFinished(Failed(names[0]), "Entry", null);
            run.Drop();

            Assert.That((run.ActiveId, run.Running, run.NeedsNewEditor), Is.EqualTo((SearchRound.NoMutant, (RunningMutant)null, false)));
            Assert.That(state.results, Is.Empty);
            Assert.That(state.tests.Select(test => test.tried), Is.All.EqualTo(0));
            string[] again = run.StartRoundOrNull();
            Assert.That(again, Is.EqualTo(names));
            Assert.That(again.Select(name => Pass(run, name)), Is.EqualTo(active));
            Assert.That(active.Any(id => id != SearchRound.NoMutant), Is.EqualTo(hasMutants));
        }

        /// <summary>
        /// When no mutant has been on yet, none is to blame. The same would happen to the next round, so another Editor has to go on.
        /// </summary>
        [Test]
        public void Stop_BeforeTheFirstTest_AsksForANewEditor()
        {
            SessionState state = State();
            SearchRun run = Run(state);

            run.StartRoundOrNull();
            run.Stop(RunnerOutcome.RuntimeError, "no");

            Assert.That(state.results, Is.Empty);
            Assert.That(state.stopped, Is.Empty);
            Assert.That(run.NeedsNewEditor, Is.True);
        }

        /// <summary>
        /// Without mutants nothing should stop a round. When something does, an earlier mutant has left it behind, so the search does not go
        /// on in this Editor.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Stop_InARoundWithoutMutants_AsksForANewEditor(bool isInATest)
        {
            SessionState state = State();
            SearchRun run = Run(state);
            Fail(run, run.StartRoundOrNull());

            run.StartRoundOrNull();
            run.TestStarted("F.A");
            if (!isInATest)
            {
                run.TestFinished(Passed("F.A"), null, null);
            }

            run.Stop(RunnerOutcome.TimeoutRunDeadline, "too long");

            Assert.That(run.NeedsNewEditor, Is.True);
            Assert.That(state.stopped, Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// A test that does not end even when it runs first in a new Editor is left out, or every Editor would get stuck in it.
        /// </summary>
        [Test]
        public void Stop_AloneInANewEditor_LeavesTheTestOut()
        {
            SessionState state = State();
            state.doubtful.Add(1);
            SearchRun run = Run(state);

            string[] names = run.StartRoundOrNull();
            run.TestStarted("F.B");
            run.Stop(RunnerOutcome.TimeoutRunDeadline, "too long");

            Assert.That(names, Is.EqualTo(new[] { "F.B" }));
            Assert.That(state.tests.Select(test => test.failedWithoutMutants), Is.EqualTo(new[] { false, true, false }));
            Assert.That(state.doubtful, Is.Empty);
            Assert.That(state.results, Is.Empty);
        }

        /// <summary>
        /// A test that fails without its mutant twice in a row shows that the Editor is in a bad state. The next Editor first finds out
        /// whether the test can run without the others, and leaves it out when it cannot.
        /// </summary>
        [Test]
        public void Complete_FailsWithoutAMutantTwice_GoesOnInANewEditor()
        {
            SessionState state = State();
            SearchRun run = Run(state);
            Fail(run, run.StartRoundOrNull());
            Fail(run, run.StartRoundOrNull());
            (bool, int, int) once = (run.NeedsNewEditor, state.doubtful.Count, state.tests.Count(test => test.failedWithoutMutants));
            bool runsAgain = run.RunsFailedAgain;
            Fail(run, run.StartRoundOrNull());
            bool isBroken = run.NeedsNewEditor;
            int[] doubtful = state.doubtful.ToArray();

            SearchRun next = Run(state);
            string[] first = next.StartRoundOrNull();
            Fail(next, first);

            Assert.That(once, Is.EqualTo((false, 0, 0)));
            Assert.That((runsAgain, run.RunsFailedAgain), Is.EqualTo((true, false)));
            Assert.That(isBroken, Is.True);
            Assert.That(doubtful, Is.EquivalentTo(new[] { 0, 1, 2 }));
            Assert.That(first, Is.EquivalentTo(Names));
            Assert.That(next.Running, Is.Null);
            Assert.That(next.NeedsNewEditor, Is.False);
            Assert.That(state.tests.All(test => test.failedWithoutMutants), Is.True);
            Assert.That(next.StartRoundOrNull(), Is.Null);
        }

        /// <summary>
        /// A test that passes without coming to the code of its mutant has not been tried with it. Neither that mutant nor the others
        /// that the test did not come to are on for it again, and nothing is recorded, as the code may run for another test.
        /// </summary>
        [Test]
        public void Complete_CodeThatRunsOnlyOnce_IsLeftOut()
        {
            SessionState state = State();
            SearchRun run = RunWith(state, new[] { 0, 1, 2 }, new[] { 3 }, new[] { 4 });

            string[] names = run.StartRoundOrNull();
            run.TestStarted("F.A");
            int first = run.ActiveId;
            passed[2] = true;
            run.TestFinished(Passed("F.A"), null, null);
            Pass(run, "F.B");
            Pass(run, "F.C");
            run.Complete(names.Select(Passed));
            string[] next = run.StartRoundOrNull();
            int second = Pass(run, "F.A");
            run.Complete(next.Select(Passed));

            Assert.That((first, second), Is.EqualTo((0, 2)));
            Assert.That(next, Is.EqualTo(new[] { "F.A" }));
            Assert.That(run.StartRoundOrNull(), Is.Null);
            Assert.That(state.results.Select(result => result.id), Is.EquivalentTo(new[] { 2, 3, 4 }));
            Assert.That(state.tests.Select(test => test.tried), Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(state.stopped, Is.Empty);
        }

        /// <summary>
        /// When only one of the cases that share a name comes to the code of the mutant, the test has been tried with it.
        /// </summary>
        [TestCase(0)]
        [TestCase(1)]
        public void Complete_OneCaseComesToTheMutant_Counts(int passing)
        {
            SessionState state = State();
            SearchRun run = RunWithCases(state, Names.Append("F.A").ToArray(), new[] { 0, 1 }, new[] { 2 }, new[] { 4 });

            string[] names = run.StartRoundOrNull();
            TestReport[] cases = { Passed("F.A"), Passed("F.A") };
            cases[1].Id = "second";
            for (int number = 0; number < cases.Length; number++)
            {
                run.TestStarted("F.A");
                passed[run.ActiveId] = number == passing;
                run.TestFinished(cases[number], null, null);
            }

            Pass(run, "F.B");
            Pass(run, "F.C");
            run.Complete(names.Except(new[] { "F.A" }).Select(Passed).Concat(cases));

            Assert.That(state.results.Select(result => (result.id, result.outcome)), Does.Contain((0, RunnerOutcome.Survived)));
        }

        /// <summary>
        /// A mutant in the setup of a fixture is on from the start of the fixture to its end, so it has been tried when the setup or the
        /// teardown came to it, and not only when a test did.
        /// </summary>
        [TestCase("setup", true)]
        [TestCase("teardown", true)]
        [TestCase("", false)]
        public void Complete_MutantOfTheFixture_CountsWhenAnythingInTheFixturePassedIt(string passedIn, bool expected)
        {
            SessionState state = State();
            SearchRun run = RunWithSetUp(state, 5);

            string[] names = run.StartRoundOrNull();
            run.SuiteStarted("F");
            int active = run.ActiveId;
            passed[5] = passedIn == "setup";
            foreach (string name in names)
            {
                run.TestStarted(name);
                run.TestFinished(Passed(name), null, null);
            }

            passed[5] |= passedIn == "teardown";
            run.SuiteFinished("F");
            run.Complete(names.Select(Passed));

            Assert.That(active, Is.EqualTo(5));
            Assert.That(state.results.Count(result => result.id == 5 && result.outcome == RunnerOutcome.Survived), Is.EqualTo(expected ? names.Length : 0));
            Assert.That(run.StartRoundOrNull(), Has.No.Member(names[0]));
        }

        // Runs the test, and returns the mutant that is on during it.
        private int Pass(SearchRun run, string name)
        {
            run.TestStarted(name);
            int active = run.ActiveId;
            if (active != SearchRound.NoMutant)
            {
                passed[active] = true;
            }

            run.TestFinished(Passed(name), null, null);
            return active;
        }

        private static void Fail(SearchRun run, string[] names)
        {
            TestReport[] reports = names.Select(Failed).ToArray();
            foreach (TestReport report in reports)
            {
                run.TestStarted(report.FullName);
                run.TestFinished(report, null, null);
            }

            run.Complete(reports);
        }

        private static TestReport Passed(string name)
        {
            return new TestReport { Id = name, FullName = name, HasPassed = true, ResultState = "Passed" };
        }

        private static TestReport Failed(string name)
        {
            return new TestReport { Id = name, FullName = name, HasFailed = true, ResultState = "Failed", Message = "Expected: 1" };
        }

        private SearchRun Run(SessionState state)
        {
            return RunWith(state, new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 });
        }

        // The mutants that each of the tests reaches, in the order of the tests.
        private SearchRun RunWith(SessionState state, params int[][] reached)
        {
            return RunWithCases(state, Names, reached);
        }

        // The names of the tests come once for each of their cases.
        private SearchRun RunWithCases(SessionState state, string[] cases, params int[][] reached)
        {
            return RunAfter(state, cases, new bool[6], reached);
        }

        // The tests reach no mutant of their own, and the setup of their fixture reaches this one.
        private SearchRun RunWithSetUp(SessionState state, int mutantId)
        {
            return RunAfter(
                state, Names, Enumerable.Range(0, 6).Select(id => id == mutantId).ToArray(), new int[0], new int[0], new int[0]);
        }

        private SearchRun RunAfter(SessionState state, string[] cases, bool[] reachedInSetUp, params int[][] reached)
        {
            ReachRecorder recorder = new ReachRecorder(6, false);
            recorder.SuiteStarted(new bool[6]);
            for (int test = 0; test < Names.Length; test++)
            {
                recorder.TestStarted(test == 0 ? reachedInSetUp : new bool[6]);
                recorder.TestFinished(Names[test], Enumerable.Range(0, 6).Select(reached[test].Contains).ToArray());
            }

            recorder.SuiteFinished("F", Names, false, new bool[6]);
            TestReach reach = recorder.Finish(cases, Array.Empty<string>(), new bool[6]);
            return new SearchRun(state, reach, Names.ToDictionary(name => name, _ => 0.1), Source, passed);
        }

        private static SessionState State()
        {
            return new SessionState
            {
                guardSeconds = 2,
                plan = Enumerable.Range(0, 6).ToList(),
                catalog = Enumerable.Range(0, 6).Select(id => new MutantRecordData { id = id, kind = "Other", mutatorName = "Any", relativePath = "A.cs" }).ToList(),
                tests = Names.Select(name => new TestRecordData { fullName = name, reached = 2 }).ToList(),
            };
        }
    }
}
