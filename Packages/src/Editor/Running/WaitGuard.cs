using System;
using System.Diagnostics;
using System.Threading;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Ends a wait of the main thread that goes on for longer than a test may take. A mutant can leave a test waiting for a task whose
    /// rest can only run on the main thread itself. Nothing that runs there can end such a wait, and the watchdog would have to kill
    /// the Editor.
    /// </summary>
    internal sealed class WaitGuard
    {
        private const int CheckMilliseconds = 100;

        // Instead of a time.
        private const long Never = long.MaxValue;
        private const long EndingNow = long.MinValue;

        private readonly Thread watched;
        private readonly Func<Thread, bool> isWaiting;
        private readonly Action beforeEnd;

        // When a wait has lasted long enough, in Stopwatch.GetTimestamp() units. Both threads change it, each with one step that
        // cannot be divided.
        private long limit = Never;
        private volatile bool hasInterrupted;
        private volatile bool installed = true;

        private WaitGuard(Thread watched, Func<Thread, bool> isWaiting, Action beforeEnd)
        {
            this.watched = watched;
            this.isWaiting = isWaiting;
            this.beforeEnd = beforeEnd;
        }

        /// <summary>
        /// Starts to watch the calling thread, which has to be the one that calls the other methods too.
        /// </summary>
        /// <param name="isWaiting">Whether a thread waits for something, as <see cref="IsWaiting"/> tells it.</param>
        /// <param name="beforeEnd">Called on another thread right before a wait is ended.</param>
        public static WaitGuard Install(Func<Thread, bool> isWaiting, Action beforeEnd)
        {
            WaitGuard guard = new WaitGuard(Thread.CurrentThread, isWaiting, beforeEnd);
            Thread thread = new Thread(guard.Watch) { IsBackground = true, Name = "UniMutation wait guard" };
            thread.Start();
            return guard;
        }

        /// <summary>
        /// Whether <paramref name="thread"/> waits in managed code, for example for a task, a lock or another thread, or sleeps.
        /// </summary>
        public static bool IsWaiting(Thread thread)
        {
            return (thread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0;
        }

        /// <summary>
        /// Lets the thread wait for this long from now on. A wait that goes on after that ends with a <see cref="ThreadInterruptedException"/>,
        /// and so does every other wait until the next call of this method or of <see cref="Off"/>.
        /// </summary>
        public void Allow(double seconds)
        {
            Off();
            Volatile.Write(ref limit, Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency));
        }

        /// <summary>
        /// Lets the thread wait for as long as it wants.
        /// </summary>
        public void Off()
        {
            // Not with a lock, because the guard could end the wait for it.
            long seen = Volatile.Read(ref limit);
            while (seen == EndingNow || Interlocked.CompareExchange(ref limit, Never, seen) != seen)
            {
                Thread.SpinWait(100);
                seen = Volatile.Read(ref limit);
            }

            if (hasInterrupted)
            {
                hasInterrupted = false;
                TakeInterruptBack();
            }
        }

        /// <summary>
        /// Stops watching.
        /// </summary>
        public void Uninstall()
        {
            installed = false;
            Off();
        }

        // An interrupt that comes when the wait is over stays, and would end the next wait instead.
        private static void TakeInterruptBack()
        {
            try
            {
                Thread.Sleep(1);
            }
            catch (ThreadInterruptedException)
            {
                // It has done nothing.
            }
        }

        private void Watch()
        {
            while (installed)
            {
                Thread.Sleep(CheckMilliseconds);
                EndWaitPastTheLimit();
            }
        }

        private void EndWaitPastTheLimit()
        {
            long seen = Volatile.Read(ref limit);
            if (Stopwatch.GetTimestamp() < seen || !isWaiting(watched))
            {
                return;
            }

            // Fails when the thread has gone on to something with another limit.
            if (Interlocked.CompareExchange(ref limit, EndingNow, seen) != seen)
            {
                return;
            }

            hasInterrupted = true;
            beforeEnd();
            watched.Interrupt();
            Volatile.Write(ref limit, seen);
        }
    }
}
