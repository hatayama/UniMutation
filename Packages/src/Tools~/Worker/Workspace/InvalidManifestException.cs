using System;

namespace UniMutation.Worker.Workspace
{
    /// <summary>
    /// The manifest cannot be trusted to restore from: it is unreadable, of another version, or incomplete.
    /// </summary>
    internal sealed class InvalidManifestException : Exception
    {
        public InvalidManifestException(string message)
            : base(message)
        {
        }
    }
}
