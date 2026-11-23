using System;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The generation reached a state it should never reach; this is a bug in UniMutation.
    /// </summary>
    internal sealed class InternalGenerationException : Exception
    {
        public InternalGenerationException(string message)
            : base(message)
        {
        }
    }
}
