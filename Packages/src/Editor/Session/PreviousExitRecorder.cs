using System;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Decides how to record the mutant an earlier Editor was running when it ended, from the saved state and the exit
    /// record the watchdog wrote.
    /// </summary>
    internal static class PreviousExitRecorder
    {
        /// <param name="currentId">The saved <see cref="SessionState.currentId"/>.</param>
        /// <param name="cancelReason">The saved <see cref="SessionState.currentCancelReason"/>.</param>
        /// <param name="lastExitText">The watchdog's exit record, such as "code=137 reason=stale", or "" when there is none.</param>
        /// <param name="hasEarlierMemory">Whether the Editor had done something before that can take a lot of memory: it had run another
        /// mutant, or imported and compiled the mutated code.</param>
        /// <exception cref="ArgumentException"><paramref name="cancelReason"/> is not one the runner writes.</exception>
        public static PreviousExitDecision Decide(int currentId, string cancelReason, string lastExitText, bool hasEarlierMemory)
        {
            if (currentId < SessionState.NothingRunning)
            {
                throw new ArgumentOutOfRangeException(nameof(currentId), currentId, "The saved current id is below " + SessionState.NothingRunning + ".");
            }

            if (cancelReason != "" && cancelReason != SessionState.CancelRunDeadline && cancelReason != SessionState.CancelLogFlood)
            {
                throw new ArgumentException("Unknown cancel reason: " + cancelReason, nameof(cancelReason));
            }

            string exitText = lastExitText.Trim();
            string reason = ValueOf(exitText, "reason=");
            if (currentId == SessionState.NothingRunning)
            {
                return PreviousExitDecision.None;
            }

            if (currentId == SessionState.Baseline)
            {
                // The next launch runs the tests again anyway.
                if (WasStopped(exitText))
                {
                    return PreviousExitDecision.None;
                }

                return reason == "memory" && hasEarlierMemory
                    ? PreviousExitDecision.RunAgain(exitText)
                    : PreviousExitDecision.Fatal("baseline did not finish: " + exitText + LimitHint(reason));
            }

            // The cancel reason is the cause: the Editor was already stopping the run when it froze or ran out of memory.
            if (cancelReason == SessionState.CancelRunDeadline)
            {
                return PreviousExitDecision.Record(RunnerOutcome.TimeoutRunDeadline, exitText);
            }

            if (cancelReason == SessionState.CancelLogFlood)
            {
                return PreviousExitDecision.Record(RunnerOutcome.LogFlood, exitText);
            }

            if (WasStopped(exitText))
            {
                return PreviousExitDecision.None;
            }

            if (reason == "stale")
            {
                return PreviousExitDecision.Record(RunnerOutcome.TimeoutWatchdog, exitText);
            }

            if (reason == "memory")
            {
                // The memory of what came before it stays in the Editor, so the mutant is not known to use too much by itself until a
                // new Editor, where it runs first, runs out of memory on it too.
                return hasEarlierMemory
                    ? PreviousExitDecision.RunAgain(exitText)
                    : PreviousExitDecision.Record(RunnerOutcome.MemoryLimit, exitText);
            }

            // "exited" with a code such as 139, "startup-timeout", or a record without a reason.
            return PreviousExitDecision.Record(RunnerOutcome.Crash, exitText);
        }

        /// <summary>
        /// Whether the whole run was stopped from outside, as by Ctrl+C or a power cut, instead of the Editor ending by itself. The watchdog
        /// leaves a record whenever an Editor froze, crashed or used too much memory. So when there is none, the watchdog was stopped too,
        /// and nothing that ran at that moment is to blame.
        /// </summary>
        public static bool WasStopped(string lastExitText)
        {
            return lastExitText.Trim() == "";
        }

        private static string ValueOf(string exitText, string key)
        {
            foreach (string field in exitText.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (field.StartsWith(key, StringComparison.Ordinal))
                {
                    return field.Substring(key.Length);
                }
            }

            return "";
        }

        // A baseline that the watchdog stopped for one of its limits fails again on every launch with the same limit, and the
        // record alone does not say which option moves it. A long --test-filter makes the test framework parse it again for
        // every test it checks, which can keep the Editor from answering for minutes without being stuck.
        private static string LimitHint(string reason)
        {
            if (reason == "stale")
            {
                return " (the Editor did not answer for ten minutes longer than --stale-seconds; a slow test or a very long"
                    + " --test-filter can take that long without being stuck, so run again with a higher --stale-seconds, or leave the"
                    + " test out with --test-filter)";
            }

            if (reason == "memory")
            {
                return " (the Editor used more memory than --memory-limit-mb; if the machine has more, run again with a higher"
                    + " --memory-limit-mb)";
            }

            return "";
        }
    }
}
