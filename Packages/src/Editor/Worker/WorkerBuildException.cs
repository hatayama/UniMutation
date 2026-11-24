using System;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// The worker could not be built from its sources.
    /// </summary>
    internal sealed class WorkerBuildException : Exception
    {
        public WorkerBuildException(string message)
            : base(message)
        {
        }
    }
}
