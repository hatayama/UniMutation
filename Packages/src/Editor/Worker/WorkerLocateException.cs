using System;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// The Editor does not ship a C# compiler and a .NET runtime that can build and run the worker.
    /// </summary>
    internal sealed class WorkerLocateException : Exception
    {
        public WorkerLocateException(string message)
            : base(message)
        {
        }
    }
}
