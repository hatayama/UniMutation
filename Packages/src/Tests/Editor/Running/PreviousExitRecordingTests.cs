using System.Collections.Generic;
using NUnit.Framework;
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
        public void RecordPreviousExit_MemoryAfterAnotherMutant_KeepsTheMutantNextWithoutAResult()
        {
            SessionState state = RunningSecondOf(7, 9);

            MutationSession.RecordPreviousExit(state, MemoryExit, "T.Last");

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
        public void RecordPreviousExit_MemoryAgainAsTheFirstMutant_RecordsOneMemoryLimit()
        {
            SessionState state = RunningSecondOf(7, 9);
            MutationSession.RecordPreviousExit(state, MemoryExit, "T.Last");
            state.currentId = 7;
            state.currentFollowsMutant = false;

            MutationSession.RecordPreviousExit(state, MemoryExit, "T.Last");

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
        public void RecordPreviousExit_FrozeWithoutMutants_NamesTheLastTest()
        {
            SessionState state = new SessionState { currentId = SessionState.Baseline };

            FatalSessionException exception = Assert.Throws<FatalSessionException>(
                () => MutationSession.RecordPreviousExit(state, "code=137 reason=stale", "T.Slow"));

            Assert.That(exception.Message, Does.StartWith("baseline did not finish: code=137 reason=stale "));
            Assert.That(exception.Message, Does.EndWith("; the last test that started: T.Slow"));
        }

        /// <summary>
        /// An Editor that froze before the first test names none.
        /// </summary>
        [Test]
        public void RecordPreviousExit_FrozeBeforeTheFirstTest_NamesNone()
        {
            SessionState state = new SessionState { currentId = SessionState.Baseline };

            FatalSessionException exception = Assert.Throws<FatalSessionException>(
                () => MutationSession.RecordPreviousExit(state, "code=139 reason=exited", ""));

            Assert.That(exception.Message, Is.EqualTo("baseline did not finish: code=139 reason=exited"));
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
