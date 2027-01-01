using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// What the worker generated for a session. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class PrepareResponseData
    {
        /// <summary>Every generated mutant, including those that cannot run.</summary>
        public MutantRecordData[] mutants = Array.Empty<MutantRecordData>();

        /// <summary>Absolute paths of the rewritten sources.</summary>
        public string[] modifiedFiles = Array.Empty<string>();

        /// <summary>Absolute paths of the files created, which are the switches.</summary>
        public string[] createdFiles = Array.Empty<string>();

        /// <summary>One for every target with a mutant to run.</summary>
        public SwitchData[] switches = Array.Empty<SwitchData>();

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/'. Empty without a revision.
        /// </summary>
        public string[] changedFiles = Array.Empty<string>();

        /// <summary>
        /// The other C# files changed since then in the targets' repositories, without those of the tests. Relative to the project
        /// with '/'.
        /// </summary>
        public string[] changedOutsideTargets = Array.Empty<string>();

        /// <summary>What became of the mutants of the request's earlier report. All zero without one.</summary>
        public MissedData missed = new MissedData();
    }
}
