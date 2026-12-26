using System;
using System.Globalization;
using System.IO;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Writes the heartbeat file, by which the watchdog tells a frozen Editor from a working one. The time of the file is the last sign
    /// of life, and the file holds how many seconds longer than usual the next one may take.
    /// </summary>
    internal sealed class Heartbeat
    {
        /// <summary>
        /// The seconds for work that nothing has measured and no mutant can freeze, such as the tests when they run without mutants.
        /// </summary>
        public const double Unmeasured = 600;

        private readonly string path;
        private readonly Func<double> seconds;
        private double lastWritten = double.NegativeInfinity;
        // No mutant is on before the first step.
        private int extra = (int)Unmeasured;
        private int writtenExtra;

        /// <param name="path">The heartbeat file.</param>
        /// <param name="seconds">Tells the time.</param>
        public Heartbeat(string path, Func<double> seconds)
        {
            this.path = path ?? throw new ArgumentNullException(nameof(path));
            this.seconds = seconds ?? throw new ArgumentNullException(nameof(seconds));
        }

        /// <summary>
        /// Tells that something starts that can keep the Editor's update from running for this many seconds longer than usual.
        /// </summary>
        public void StepStarts(double extraSeconds)
        {
            extra = (int)Math.Ceiling(extraSeconds);
            // The watchdog may wait too long for a fast test after a slow one, but never too short. Only ten minutes are too much: the first
            // mutant after the run without mutants can freeze the Editor.
            bool followsUnmeasured = writtenExtra >= Unmeasured && extra < writtenExtra;
            if (extra > writtenExtra || followsUnmeasured)
            {
                Write();
                return;
            }

            WriteThrottled();
        }

        /// <summary>
        /// Writes the heartbeat at most once a second, since the Editor calls this on every update.
        /// </summary>
        public void WriteThrottled()
        {
            if (seconds() - lastWritten >= 1)
            {
                Write();
            }
        }

        private void Write()
        {
            lastWritten = seconds();
            writtenExtra = extra;
            File.WriteAllText(path, extra.ToString(CultureInfo.InvariantCulture));
        }
    }
}
