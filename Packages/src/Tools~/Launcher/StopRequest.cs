using System.Threading;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Whether the launcher has been asked to stop, as by Ctrl+C. Everything that waits for the Editor looks at it, so that the Editor
    /// never outlives the launcher that watches it.
    /// </summary>
    internal sealed class StopRequest
    {
        private const int DelayMilliseconds = 1000;

        private readonly ManualResetEventSlim requested = new ManualResetEventSlim();

        public bool IsRequested => requested.IsSet;

        public void Request()
        {
            requested.Set();
        }

        /// <summary>
        /// Whether an Editor that has just ended by itself did so because of the stop. Ctrl+C in a terminal reaches the Editor too, and its
        /// end can be seen before the stop is requested here, so this waits a moment for that.
        /// </summary>
        public bool HasEndedEditor()
        {
            return WaitFor(DelayMilliseconds);
        }

        /// <summary>
        /// Waits for the given time at most. Returns true as soon as the stop is requested.
        /// </summary>
        public bool WaitFor(int milliseconds)
        {
            return requested.Wait(milliseconds);
        }
    }
}
