using System;
using System.Threading.Tasks;

namespace UniMutationSample
{
    /// <summary>
    /// A task whose mutant leaves a test waiting on the main thread for something that only the main thread can do.
    /// </summary>
    public static class SampleWaits
    {
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
        public static async Task<int> CountAsync(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            // The rest runs on the main thread, in the next update of the Editor.
            await Task.Yield();
            return count;
        }

        public static int Twice(int count)
        {
            return count * 2;
        }
    }
}
