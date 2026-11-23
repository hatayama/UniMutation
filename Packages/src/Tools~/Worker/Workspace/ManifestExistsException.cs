using System;

namespace UniMutation.Worker.Workspace
{
    /// <summary>
    /// A manifest of an earlier session is still there, so its changes must be restored before new ones are written.
    /// </summary>
    internal sealed class ManifestExistsException : Exception
    {
        public ManifestExistsException(string message)
            : base(message)
        {
        }
    }
}
