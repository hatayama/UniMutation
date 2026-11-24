using System;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// A run could not be prepared: the target or tests are wrong, or the worker failed.
    /// </summary>
    internal sealed class PrepareFailedException : Exception
    {
        public PrepareFailedException(string message)
            : base(message)
        {
        }
    }
}
