using System;
using System.Globalization;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The watchdog's log: watchdog.log in the output folder, with each line also shown on the error output.
    /// </summary>
    internal sealed class WatchdogLog
    {
        private readonly string path;
        private readonly TextWriter errors;
        private readonly object gate = new object();

        public WatchdogLog(string outputDirectory, TextWriter errors)
        {
            path = Path.Combine(outputDirectory, "watchdog.log");
            this.errors = errors;
        }

        /// <summary>
        /// Writes a timestamped line to the log and the line to the error output.
        /// </summary>
        public void Line(string message)
        {
            string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            lock (gate)
            {
                FileRetry.Run(() => File.AppendAllText(path, stamp + " " + message + "\n"));
                errors.WriteLine("watchdog: " + message);
            }
        }

        /// <summary>
        /// Writes a line to the log only, as it is; used for the output of the processes the watchdog runs.
        /// </summary>
        public void Raw(string text)
        {
            lock (gate)
            {
                FileRetry.Run(() => File.AppendAllText(path, text + "\n"));
            }
        }
    }
}
