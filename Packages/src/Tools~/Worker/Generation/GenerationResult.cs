using System.Collections.Generic;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// What a generation produced: the mutants, the rewritten sources, and the switch files to add.
    /// </summary>
    internal sealed class GenerationResult
    {
        public GenerationResult(IReadOnlyList<MutantRecord> mutants, IReadOnlyList<ModifiedFile> modifiedFiles,
            IReadOnlyList<GeneratedSwitch> switches, IReadOnlyList<string> changedFiles, IReadOnlyList<string> changedOutsideTargets,
            MissedRecord missed)
        {
            Mutants = mutants;
            ModifiedFiles = modifiedFiles;
            Switches = switches;
            ChangedFiles = changedFiles;
            ChangedOutsideTargets = changedOutsideTargets;
            Missed = missed;
        }

        /// <summary>Mutants in id order.</summary>
        public IReadOnlyList<MutantRecord> Mutants { get; }

        /// <summary>Rewritten sources; files without changes are not listed, nor are those of a target without a mutant to run.</summary>
        public IReadOnlyList<ModifiedFile> ModifiedFiles { get; }

        /// <summary>One for every target with a mutant to run, in the order of the request.</summary>
        public IReadOnlyList<GeneratedSwitch> Switches { get; }

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/'.
        /// Empty without a revision.
        /// </summary>
        public IReadOnlyList<string> ChangedFiles { get; }

        /// <summary>
        /// The C# files changed since then that are neither in a target nor in a test assembly, relative to the project with '/'.
        /// Empty without a revision, and in the result of a single target.
        /// </summary>
        public IReadOnlyList<string> ChangedOutsideTargets { get; }

        /// <summary>What became of the mutants of the request's earlier report. All zero without one.</summary>
        public MissedRecord Missed { get; }
    }
}
