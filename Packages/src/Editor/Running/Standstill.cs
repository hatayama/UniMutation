using System;
using System.Threading;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Notices when the whole Editor has stood still for a while, as it does when the computer sleeps. How a run of tests ends then says
    /// nothing: where the clocks go on meanwhile, as on Windows, its tests seem to hang, and what they wait for can be gone afterwards.
    /// </summary>
    internal sealed class Standstill
    {
        private const int LookMilliseconds = 1000;

        // A thread that only sleeps gets its turn in time also on a busy computer. A large garbage collection can keep it waiting a little.
        private const double LongestPause = 5;

        // Runs that keep every thread waiting themselves do so every time, so no more than this many in a row run again.
        private const int RunsAgainInARow = 3;

        private readonly Func<double> seconds;
        private double lastLook;
        private volatile bool hasHappened;
        private int againInARow;

        /// <param name="seconds">Tells the time, by a clock that goes on while the computer sleeps.</param>
        public Standstill(Func<double> seconds)
        {
            this.seconds = seconds;
            lastLook = seconds();
        }

        /// <summary>
        /// Starts a thread that looks at the time all the time. It ends with the Editor.
        /// </summary>
        public static Standstill Watch()
        {
            // Not the Stopwatch, which stops while a Mac sleeps.
            Standstill standstill = new Standstill(() => (double)DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond);
            Thread thread = new Thread(standstill.LookAgainAndAgain) { IsBackground = true, Name = "UniMutation standstill" };
            thread.Start();
            return standstill;
        }

        /// <summary>
        /// Has to be called about once a second, by a thread that nothing else keeps busy.
        /// </summary>
        public void Look()
        {
            double now = seconds();
            // Before the new time is there to read: another thread that reads it then finds this set too.
            if (now - Volatile.Read(ref lastLook) > LongestPause)
            {
                hasHappened = true;
            }

            Volatile.Write(ref lastLook, now);
        }

        /// <summary>
        /// Tells that a run of tests starts. What was before says nothing about it.
        /// </summary>
        public void RunStarts()
        {
            Look();
            hasHappened = false;
        }

        /// <summary>
        /// Tells that the run has ended. Returns whether it has to run again, because the Editor has stood still meanwhile. When that was
        /// so for a few runs in a row, the next ones count all the same, until there is one without a standstill.
        /// </summary>
        public bool RunEnds()
        {
            // The run can end before the thread has its turn again.
            Look();
            if (!hasHappened)
            {
                againInARow = 0;
                return false;
            }

            againInARow += 1;
            return againInARow <= RunsAgainInARow;
        }

        private void LookAgainAndAgain()
        {
            while (true)
            {
                Thread.Sleep(LookMilliseconds);
                Look();
            }
        }
    }
}
