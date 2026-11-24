using System;
using System.IO;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Writes the time to the heartbeat file, which the watchdog watches to tell a frozen Editor from a working one.
    /// </summary>
    internal sealed class Heartbeat
    {
        private readonly string path;
        private DateTime lastWrittenUtc = DateTime.MinValue;

        public Heartbeat(string path)
        {
            this.path = path ?? throw new ArgumentNullException(nameof(path));
        }

        /// <summary>Writes the heartbeat at most once a second, since the Editor calls this on every update.</summary>
        public void WriteThrottled()
        {
            if ((DateTime.UtcNow - lastWrittenUtc).TotalSeconds < 1)
            {
                return;
            }

            Write();
        }

        /// <summary>Writes the heartbeat now, before work that keeps the Editor's update from running.</summary>
        public void Write()
        {
            lastWrittenUtc = DateTime.UtcNow;
            File.WriteAllText(path, lastWrittenUtc.ToString("o"));
        }
    }
}
