using System;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Has the errors that earlier tests have left behind logged while no test runs. A task that nobody waits for goes on after its test,
    /// and the exception it ends with is often only logged once the garbage collector finds the task. Such an error fails the test that
    /// runs at that moment, or stops the test framework when it is about to start one.
    /// </summary>
    internal sealed class Aftermath
    {
        private readonly Func<double> seconds;
        private readonly Action collect;
        private double startedAt;
        private bool isStarted;
        private bool hasCollected;

        /// <param name="seconds">Tells the time.</param>
        /// <param name="collect">Finds what nothing uses any more, and has it cleaned up.</param>
        public Aftermath(Func<double> seconds, Action collect)
        {
            this.seconds = seconds;
            this.collect = collect;
        }

        /// <summary>
        /// Starts it or goes on with it, once per update. Returns whether it is over, and the next call then starts anew.
        /// </summary>
        /// <param name="patience">How many seconds the tasks that still run may take to end.</param>
        public bool IsOver(double patience)
        {
            // Some errors are passed on to the main thread, which logs them only before the next update.
            if (hasCollected)
            {
                isStarted = false;
                hasCollected = false;
                return true;
            }

            startedAt = isStarted ? startedAt : seconds();
            isStarted = true;
            if (seconds() - startedAt >= patience)
            {
                collect();
                hasCollected = true;
            }

            return false;
        }
    }
}
