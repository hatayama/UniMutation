using System;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Finds out which mutants the Editor reaches again and again while it is idle, for example in a handler of the project that works
    /// twice a second. A test that waits for frames would seem to reach them too.
    /// </summary>
    internal sealed class IdleWatch
    {
        // Longer than the pauses that such code usually makes, and short enough to be paid at every launch.
        private const double HalfSeconds = 1;

        // Just after its start the Editor can be busy for longer than that, and then such code has hardly had a turn.
        private const int HalfUpdates = 10;

        private readonly Func<bool[], bool[]> exchange;
        private readonly int size;
        private readonly Func<double> seconds;
        private bool isStarted;
        private double halfEnds;
        private int updatesInHalf;
        private bool[] firstHalf;

        /// <param name="exchange">Has every mutant that is reached from now on marked in the given array, by id, and returns the marks
        /// made until now.</param>
        /// <param name="size">One more than the highest mutant id.</param>
        /// <param name="seconds">Tells the time.</param>
        public IdleWatch(Func<bool[], bool[]> exchange, int size, Func<double> seconds)
        {
            this.exchange = exchange;
            this.size = size;
            this.seconds = seconds;
        }

        /// <summary>
        /// Starts the watch or goes on with it, once per update. Returns null until it is over, and then the mutants that were reached in
        /// both halves. What ran in only one of them does not run again and again, such as the last steps of the Editor's start.
        /// </summary>
        public bool[] ReachedOrNull()
        {
            updatesInHalf++;
            if (isStarted && (seconds() < halfEnds || updatesInHalf < HalfUpdates))
            {
                return null;
            }

            bool[] half = exchange(new bool[size]);
            halfEnds = seconds() + HalfSeconds;
            updatesInHalf = 0;
            if (!isStarted)
            {
                isStarted = true;
                return null;
            }

            if (firstHalf == null)
            {
                firstHalf = half;
                return null;
            }

            return firstHalf.Zip(half, (first, second) => first && second).ToArray();
        }
    }
}
