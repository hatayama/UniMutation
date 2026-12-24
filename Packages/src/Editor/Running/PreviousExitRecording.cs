using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Records what the previous Editor was running when it ended, and leaves nothing running in the saved state.
    /// </summary>
    internal static class PreviousExitRecording
    {
        private const int FirstEditor = 1;

        /// <param name="state">The saved state, in which <see cref="SessionState.attempt"/> is already the number of this Editor.</param>
        /// <param name="lastExitText">The watchdog's exit record, or "" when there is none.</param>
        /// <param name="currentText">The test that had started last, or "". In a round of a search, a <see cref="RunningMutant"/>.</param>
        /// <returns>A line for the log that tells what became of the mutant or the test that was running, or "" when none was.</returns>
        /// <exception cref="FatalSessionException">The previous Editor froze or crashed while the original code was tested, or used too much
        /// memory for it alone.</exception>
        public static string Record(SessionState state, string lastExitText, string currentText)
        {
            string line = state.currentId == SessionState.Round
                ? RecordRound(state, lastExitText, RunningMutant.ParseOrNull(currentText))
                : RecordMutant(state, lastExitText, currentText);
            state.currentId = SessionState.NothingRunning;
            state.currentCancelReason = "";
            state.currentFollowsMutant = false;
            return line;
        }

        private static string RecordMutant(SessionState state, string lastExitText, string lastStartedTest)
        {
            int id = state.currentId;
            PreviousExitDecision decision = PreviousExitRecorder.Decide(id, state.currentCancelReason, lastExitText, HasEarlierMemory(state));
            switch (decision.Kind)
            {
                case PreviousExitKind.Fatal:
                    throw new FatalSessionException(
                        decision.Detail + (lastStartedTest == "" ? "" : "; the last test that started: " + lastStartedTest));
                case PreviousExitKind.RunAgain when id == SessionState.Baseline:
                    return "the tests ran out of memory without mutants in the Editor that compiled the mutated code; running them again ("
                        + decision.Detail + ")";
                case PreviousExitKind.RunAgain:
                    // The mutant stays at nextIndex, so it is the next one this Editor starts.
                    PlanProgress.RequireNext(state, id);
                    return RunAgainLine(id, decision);
                case PreviousExitKind.Record:
                    PlanProgress.Add(state, ResultOf(id, decision, lastStartedTest));
                    return RecordedLine(id, decision);
                default:
                    return "";
            }
        }

        // What the round had found out is lost, except for the mutant that was on when the Editor ended.
        private static string RecordRound(SessionState state, string lastExitText, RunningMutant running)
        {
            if (running == null || PreviousExitRecorder.WasStopped(lastExitText))
            {
                return "";
            }

            if (running.MutantId == SearchRound.NoMutant)
            {
                SearchProgress.AddFailedWithoutMutants(state, new[] { running.TestName }, false);
                return "left out because it stopped the Editor without a mutant: " + running.TestName;
            }

            PreviousExitDecision decision = PreviousExitRecorder.Decide(
                running.MutantId, state.currentCancelReason, lastExitText, HasEarlierMemory(state));
            if (decision.Kind == PreviousExitKind.RunAgain)
            {
                return RunAgainLine(running.MutantId, decision);
            }

            SearchProgress.Add(state, new[] { (running.TestName, ResultOf(running.MutantId, decision, running.TestName)) });
            return RecordedLine(running.MutantId, decision);
        }

        // The first Editor of a run has imported and compiled the mutated code before it runs the tests, and the memory of that stays in
        // it. The next ones find the code compiled.
        private static bool HasEarlierMemory(SessionState state)
        {
            return state.currentFollowsMutant || state.attempt == FirstEditor + 1;
        }

        private static MutantResultData ResultOf(int id, PreviousExitDecision decision, string lastStartedTest)
        {
            return new MutantResultData { id = id, outcome = decision.Outcome, lastStartedTest = lastStartedTest, detail = decision.Detail };
        }

        private static string RunAgainLine(int id, PreviousExitDecision decision)
        {
            return "mutant " + id + " ran out of memory after others or after the compilation; running it again (" + decision.Detail + ")";
        }

        private static string RecordedLine(int id, PreviousExitDecision decision)
        {
            return "mutant " + id + " -> " + decision.Outcome + " (" + decision.Detail + ")";
        }
    }
}
