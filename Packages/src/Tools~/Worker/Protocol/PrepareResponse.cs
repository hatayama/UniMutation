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

        /// <summary>Absolute paths of the files created, which are the switches.</summary>
        public string[] CreatedFiles { get; set; } = Array.Empty<string>();

        /// <summary>One for every target with a mutant to run.</summary>
        public SwitchRecord[] Switches { get; set; } = Array.Empty<SwitchRecord>();

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/'. Empty without a revision.
        /// </summary>
        public string[] ChangedFiles { get; set; } = Array.Empty<string>();

        /// <summary>
        /// The other C# files changed since then in the targets' repositories, without those of the tests. Relative to the project
        /// with '/'.
        /// </summary>
        public string[] ChangedOutsideTargets { get; set; } = Array.Empty<string>();

        /// <summary>What became of the mutants of the request's earlier report. All zero without one.</summary>
        public MissedRecord Missed { get; set; } = new MissedRecord();
    }
}
