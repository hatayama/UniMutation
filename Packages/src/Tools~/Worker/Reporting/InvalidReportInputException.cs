using System;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// The run's results contradict themselves or the generation, so no report can be trusted from them.
    /// </summary>
    internal sealed class InvalidReportInputException : Exception
    {
        public InvalidReportInputException(string message)
            : base(message)
        {
        }
    }
}
