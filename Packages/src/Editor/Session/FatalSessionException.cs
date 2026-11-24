using System;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Thrown when the session cannot go on: the mutated files are restored and the Editor exits with the fatal code.
    /// </summary>
    internal sealed class FatalSessionException : Exception
    {
        public FatalSessionException(string message)
            : base(message)
        {
        }
    }
}
