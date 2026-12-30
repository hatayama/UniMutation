using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// What became of the mutants that an earlier run missed, when a run is limited to those. The field names are the worker's
    /// protocol names.
    /// </summary>
    [Serializable]
    internal sealed class MissedData
    {
        /// <summary>Number of mutants that no test detected in the earlier run.</summary>
        public int earlier;

        /// <summary>Number of those that are still in the code but can no longer run.</summary>
        public int cannotRun;

        /// <summary>Those that are not among this run's mutants, as the earlier report has them.</summary>
        public MutantRecordData[] notFound = Array.Empty<MutantRecordData>();
    }
}
