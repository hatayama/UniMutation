using System.Collections.Generic;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// What a generation produced: the mutants, the rewritten sources, and the switch file to add.
    /// </summary>
    internal sealed class GenerationResult
    {
        public GenerationResult(IReadOnlyList<MutantRecord> mutants, IReadOnlyList<ModifiedFile> modifiedFiles,
            string switchPath, string switchText, IReadOnlyList<string> changedFiles)
        {
            Mutants = mutants;
            ModifiedFiles = modifiedFiles;
            SwitchPath = switchPath;
            SwitchText = switchText;
            ChangedFiles = changedFiles;
        }

        /// <summary>Mutants in id order.</summary>
        public IReadOnlyList<MutantRecord> Mutants { get; }

        /// <summary>Rewritten sources in ordinal path order; files without changes are not listed.</summary>
        public IReadOnlyList<ModifiedFile> ModifiedFiles { get; }

        public string SwitchPath { get; }

        public string SwitchText { get; }

        /// <summary>
        /// The sources changed since the request's revision, relative to the project with '/', in ordinal path order.
        /// Empty without a revision.
        /// </summary>
        public IReadOnlyList<string> ChangedFiles { get; }
    }
}
