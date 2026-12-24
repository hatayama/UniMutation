using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Running
{
    public class PreviousExitRecordingTests
    {
        private const string MemoryExit = "code=137 reason=memory";

        /// <summary>
        /// A mutant the Editor ran out of memory on after other mutants stays the next one to run, without a result, so the
        /// next Editor starts it again with nothing running.
        /// </summary>
        [Test]
        public void Record_MemoryAfterAnotherMutant_KeepsTheMutantNextWithoutAResult()
        {
            SessionState state = RunningSecondOf(7, 9);

            PreviousExitRecording.Record(state, MemoryExit, "T.Last");

            Assert.That(state.results, Is.Empty);
            Assert.That(state.nextIndex, Is.EqualTo(0));
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
            Assert.That(state.currentFollowsMutant, Is.False);
        }

        /// <summary>
        /// A mutant that runs out of memory again as the first mutant of a new Editor is recorded once as MemoryLimit, and
        /// the session moves on to the next mutant.
        /// </summary>
        [Test]
        public void Record_MemoryAgainAsTheFirstMutant_RecordsOneMemoryLimit()
        {
            SessionState state = RunningSecondOf(7, 9);
            PreviousExitRecording.Record(state, MemoryExit, "T.Last");
            state.currentId = 7;
            state.currentFollowsMutant = false;

            PreviousExitRecording.Record(state, MemoryExit, "T.Last");

            Assert.That(state.results.Count, Is.EqualTo(1));
            Assert.That(state.results[0].id, Is.EqualTo(7));
            Assert.That(state.results[0].outcome, Is.EqualTo(RunnerOutcome.MemoryLimit));
            Assert.That(state.nextIndex, Is.EqualTo(1));
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
        }

        /// <summary>
        /// When the Editor froze while the tests ran without mutants, the message names the test that had started last. That is the one to
        /// make faster or to leave out, and nothing else tells it.
        /// </summary>
        [Test]
        public void Record_FrozeWithoutMutants_NamesTheLastTest()
        {
            SessionState state = new SessionState { currentId = SessionState.Baseline };

            FatalSessionException exception = Assert.Throws<FatalSessionException>(
                () => PreviousExitRecording.Record(state, "code=137 reason=stale", "T.Slow"));

            Assert.That(exception.Message, Does.StartWith("baseline did not finish: code=137 reason=stale "));
            Assert.That(exception.Message, Does.EndWith("; the last test that started: T.Slow"));
        }

        /// <summary>
        /// An Editor that froze before the first test names none.
        /// </summary>
        [Test]
        public void Record_FrozeBeforeTheFirstTest_NamesNone()
        {
            SessionState state = new SessionState { currentId = SessionState.Baseline };

            FatalSessionException exception = Assert.Throws<FatalSessionException>(
                () => PreviousExitRecording.Record(state, "code=139 reason=exited", ""));

            Assert.That(exception.Message, Is.EqualTo("baseline did not finish: code=139 reason=exited"));
        }

        /// <summary>
        /// The first Editor of a run has compiled the mutated code before it runs the tests, and the memory of that stays in it. So when it
        /// runs out of memory without mutants, the next one runs the tests again. When that happens to a later one too, the tests alone
        /// need more than the limit.
        /// </summary>
        [Test]
        public void Record_MemoryWithoutMutants_EndsTheRunOnlyInALaterEditor()
        {
            SessionState state = new SessionState { currentId = SessionState.Baseline, attempt = 2 };

            string line = PreviousExitRecording.Record(state, MemoryExit, "T.A");
            int current = state.currentId;
            state.currentId = SessionState.Baseline;
            state.attempt = 3;

            Assert.That(line, Does.Contain("running them again"));
            Assert.That(current, Is.EqualTo(SessionState.NothingRunning));
            Assert.Throws<FatalSessionException>(() => PreviousExitRecording.Record(state, MemoryExit, "T.A"));
        }

        /// <summary>
        /// When the Editor froze in a round of a search, only the mutant that was on is to blame. It is recorded with its test and does not
        /// run again.
        /// </summary>
        [Test]
        public void Record_FrozeInARound_RecordsTheMutantThatWasOn()
        {
            SessionState state = InRound(true);

            string line = PreviousExitRecording.Record(state, "code=137 reason=stale", new RunningMutant(9, "T.B").ToText());

            Assert.That(line, Does.StartWith("mutant 9 -> TimeoutWatchdog"));
            Assert.That(
                state.results.Select(result => (result.id, result.outcome, result.lastStartedTest)),
                Is.EqualTo(new[] { (9, RunnerOutcome.TimeoutWatchdog, "T.B") }));
            Assert.That(state.stopped, Is.EqualTo(new[] { 9 }));
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
            Assert.That(state.nextIndex, Is.EqualTo(0), "a search does not go through the plan");
        }

        /// <summary>
        /// The memory of the rounds before stays in the Editor, so only running out of memory in the first round is the fault of the mutant.
        /// </summary>
        [TestCase(true, 0)]
        [TestCase(false, 1)]
        public void Record_MemoryInARound_BlamesTheMutantOnlyInTheFirstOne(bool followsRound, int recorded)
        {
            SessionState state = InRound(followsRound);

            PreviousExitRecording.Record(state, MemoryExit, new RunningMutant(9, "T.B").ToText());

            Assert.That(state.results.Count, Is.EqualTo(recorded));
            Assert.That(state.stopped.Count, Is.EqualTo(recorded));
        }

        /// <summary>
        /// Between two rounds, and before the first test of one, no mutant is to blame.
        /// </summary>
        [Test]
        public void Record_EndedBetweenRounds_RecordsNothing()
        {
            SessionState state = InRound(true);

            string line = PreviousExitRecording.Record(state, "code=139 reason=exited", "");

            Assert.That(line, Is.Empty);
            Assert.That(state.results, Is.Empty);
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
        }

        /// <summary>
        /// A test that freezes a new Editor before any mutant has been on cannot run without the others. It is left out, or the next Editor
        /// would freeze in it again.
        /// </summary>
        [Test]
        public void Record_FrozeInATestWithoutAMutantToBlame_LeavesTheTestOut()
        {
            SessionState state = InRound(false);
            state.doubtful.Add(1);

            string line = PreviousExitRecording.Record(
                state, "code=137 reason=stale", new RunningMutant(SearchRound.NoMutant, "T.B").ToText());

            Assert.That(line, Does.EndWith("T.B"));
            Assert.That(state.results, Is.Empty);
            Assert.That(state.tests.Select(test => test.failedWithoutMutants), Is.EqualTo(new[] { false, true }));
            Assert.That(state.doubtful, Is.Empty);
        }

        /// <summary>
        /// A mutant that was on when the whole run was stopped from outside stays the next one to run and gets no result.
        /// </summary>
        [Test]
        public void Record_RunWasStopped_RunsTheMutantAgain()
        {
            SessionState state = RunningSecondOf(7, 9);

            PreviousExitRecording.Record(state, "", "T.Last");

            Assert.That(state.results, Is.Empty);
            Assert.That(state.nextIndex, Is.EqualTo(0));
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
        }

        /// <summary>
        /// When a search was stopped from outside in the middle of a round, neither the mutant that was on nor a test that ran without one
        /// has done anything wrong. The mutant gets no result, and the test is not left out.
        /// </summary>
        [TestCase(9)]
        [TestCase(SearchRound.NoMutant)]
        public void Record_SearchWasStopped_BlamesNothing(int mutantId)
        {
            SessionState state = InRound(true);

            PreviousExitRecording.Record(state, "", new RunningMutant(mutantId, "T.B").ToText());

            Assert.That(state.results, Is.Empty);
            Assert.That(state.stopped, Is.Empty);
            Assert.That(state.tests.Any(test => test.failedWithoutMutants), Is.False);
            Assert.That(state.currentId, Is.EqualTo(SessionState.NothingRunning));
        }

        private static SessionState InRound(bool followsRound)
        {
            return new SessionState
            {
                findUselessTests = true,
                plan = new List<int> { 7, 9 },
                tests = new List<TestRecordData> { new TestRecordData { fullName = "T.A", reached = 2 }, new TestRecordData { fullName = "T.B", reached = 2 } },
                currentId = SessionState.Round,
                currentFollowsMutant = followsRound,
            };
        }

        // The state an Editor saves when it starts mutant first of the plan after it has run another mutant.
        private static SessionState RunningSecondOf(int first, int second)
        {
            return new SessionState
            {
                plan = new List<int> { first, second },
                nextIndex = 0,
                currentId = first,
                currentFollowsMutant = true,
            };
        }
    }
}
