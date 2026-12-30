using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// What became of the mutants that an earlier run missed, when a run is limited to those. All that are neither in
    /// <see cref="CannotRun"/> nor in <see cref="NotFound"/> run again.
    /// </summary>
    internal sealed class MissedRecord
    {
        /// <summary>Number of mutants that no test detected in the earlier run.</summary>
        public int Earlier { get; set; }

        /// <summary>Number of those that are still in the code but can no longer run, for example because they do not compile.</summary>
        public int CannotRun { get; set; }

        /// <summary>Those that are not among this run's mutants, as the earlier report has them.</summary>
        public MutantRecord[] NotFound { get; set; } = Array.Empty<MutantRecord>();
    }
}
