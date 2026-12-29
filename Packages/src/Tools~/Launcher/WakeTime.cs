namespace UniMutation.Launcher
{
    /// <summary>
    /// Tells when the computer last woke up from sleep. No process runs while it sleeps, so that time is no sign of a frozen Editor.
    /// </summary>
    internal sealed class WakeTime
    {
        // The watchdog looks at the Editor every two seconds. On a busy computer a look can come some seconds late.
        private const long LongestPauseAwake = 10;

        private long lastLook;

        public WakeTime(long startedAt)
        {
            lastLook = startedAt;
            Latest = startedAt;
        }

        /// <summary>When the computer woke up last, or the start when it has not slept since.</summary>
        public long Latest { get; private set; }

        /// <summary>Whether the computer has slept since the start.</summary>
        public bool HasSlept { get; private set; }

        /// <summary>
        /// Has to be called at each look at the Editor, with the time. Returns how many seconds the computer has slept since the last
        /// look, or 0. It has slept when the look comes much later than planned.
        /// </summary>
        public long Look(long now)
        {
            long pause = now - lastLook;
            lastLook = now;
            if (pause <= LongestPauseAwake)
            {
                return 0;
            }

            Latest = now;
            HasSlept = true;
            return pause;
        }
    }
}
