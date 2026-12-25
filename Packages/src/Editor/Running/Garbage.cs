using System;
using System.Threading.Tasks;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Finds what nothing uses any more, and has it cleaned up.
    /// </summary>
    internal sealed class Garbage
    {
        private static readonly TimeSpan Longest = TimeSpan.FromSeconds(1);

        private Task finalizers = Task.CompletedTask;

        /// <summary>
        /// Returns when the finalizers have run, or after a second when one of them takes longer.
        /// </summary>
        public void Collect()
        {
            GC.Collect();
            // A finalizer that never ends must not take up one more thread each time.
            if (finalizers.IsCompleted)
            {
                // Not on this thread: a finalizer of the project that needs the main thread would never end then.
                finalizers = Task.Run(GC.WaitForPendingFinalizers);
            }

            finalizers.Wait(Longest);
        }
    }
}
