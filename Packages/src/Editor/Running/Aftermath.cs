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
        private readonly double rest;
        private double startedAt;
        private double restsUntil;
        private bool isStarted;
        private bool hasCollected;

        /// <param name="seconds">Tells the time.</param>
        /// <param name="collect">Finds what nothing uses any more, and has it cleaned up.</param>
        /// <param name="rest">After a collection, none is made for this many times as long as it took. With 9, they take a tenth of the time
        /// at most, however much memory is in use.</param>
        public Aftermath(Func<double> seconds, Action collect, double rest)
        {
            this.seconds = seconds;
            this.collect = collect;
            this.rest = rest;
        }

        /// <summary>
        /// Has the next one collect in any case, however long the last collection took.
        /// </summary>
        public void EndRest()
        {
            restsUntil = 0;
        }

        /// <summary>
        /// Starts it or goes on with it, once per update. Returns whether it is over, and the next call then starts anew.
        /// </summary>
        /// <param name="patience">How many seconds the tasks that still run may take to end. Only with 0 it can rest, and is over at once then.
        /// </param>
        public bool IsOver(double patience)
        {
            // Some errors are passed on to the main thread, which logs them only before the next update.
            if (hasCollected)
            {
                isStarted = false;
                hasCollected = false;
                return true;
            }

            double now = seconds();
            if (!isStarted && patience <= 0 && now < restsUntil)
            {
                return true;
            }

            startedAt = isStarted ? startedAt : now;
            isStarted = true;
            if (now - startedAt >= patience)
            {
                collect();
                double end = seconds();
                restsUntil = end + rest * (end - now);
                hasCollected = true;
            }

            return false;
        }
    }
}
