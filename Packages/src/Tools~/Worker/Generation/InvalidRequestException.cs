using System;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The prepare request cannot be carried out as given (missing files, bad settings, leftovers from an earlier run).
    /// </summary>
    internal sealed class InvalidRequestException : Exception
    {
        public InvalidRequestException(string message)
            : base(message)
        {
        }
    }
}
