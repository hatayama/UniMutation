using System;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// A process was still running at its timeout and was stopped.
    /// </summary>
    internal sealed class WorkerTimeoutException : Exception
    {
        public WorkerTimeoutException(string message)
            : base(message)
        {
        }
    }
}
