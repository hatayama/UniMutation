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

        /// <summary>Absolute paths of the files created, such as the switch.</summary>
        public string[] createdFiles = Array.Empty<string>();

        /// <summary>Full name of the generated switch type the runner sets the active mutant on.</summary>
        public string switchTypeName = "";

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/'. Empty without a revision.
        /// </summary>
        public string[] changedFiles = Array.Empty<string>();
    }
}
