using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// One mutant as the reports show it: what the generation recorded, the run's result if it ran, and the status
    /// both map to.
    /// </summary>
    internal sealed class ReportedMutant
    {
        public ReportedMutant(MutantRecord mutant, MutantResultRecord? result, ReportedStatus reported)
        {
            Mutant = mutant;
            Result = result;
            Reported = reported;
        }

        public MutantRecord Mutant { get; }

        /// <summary>The run's result; null when the mutant did not run.</summary>
        public MutantResultRecord? Result { get; }

        public ReportedStatus Reported { get; }
    }
}
