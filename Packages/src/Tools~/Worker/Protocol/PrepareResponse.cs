using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// The mutants the worker generated and the files it changed or created (or would, in a dry run).
    /// </summary>
    internal sealed class PrepareResponse
    {
        public MutantRecord[] Mutants { get; set; } = Array.Empty<MutantRecord>();

        /// <summary>Absolute paths of the rewritten sources.</summary>
        public string[] ModifiedFiles { get; set; } = Array.Empty<string>();

        /// <summary>Absolute paths of the files created, such as the switch.</summary>
        public string[] CreatedFiles { get; set; } = Array.Empty<string>();

        /// <summary>Full name of the generated switch type the editor sets the active mutant on.</summary>
        public string SwitchTypeName { get; set; } = "";

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/'. Empty without a revision.
        /// </summary>
        public string[] ChangedFiles { get; set; } = Array.Empty<string>();
    }
}
