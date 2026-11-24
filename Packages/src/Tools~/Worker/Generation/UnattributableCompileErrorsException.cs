using System;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The mutated code has compile errors that rolling back mutants cannot remove.
    /// </summary>
    internal sealed class UnattributableCompileErrorsException : Exception
    {
        public UnattributableCompileErrorsException(string message)
            : base(message)
        {
        }
    }
}
