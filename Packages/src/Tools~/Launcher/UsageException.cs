using System;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Wrong command-line arguments; the launcher shows the message with its usage and exits with 64.
    /// </summary>
    internal sealed class UsageException : Exception
    {
        public UsageException(string message)
            : base(message)
        {
        }
    }
}
