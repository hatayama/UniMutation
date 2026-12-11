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
