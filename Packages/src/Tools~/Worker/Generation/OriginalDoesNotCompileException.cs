using System;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The target sources do not compile before any mutation, so there is nothing meaningful to mutate.
    /// </summary>
    internal sealed class OriginalDoesNotCompileException : Exception
    {
        public OriginalDoesNotCompileException(string message)
            : base(message)
        {
        }
    }
}
