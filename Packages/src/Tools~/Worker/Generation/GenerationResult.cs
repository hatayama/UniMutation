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
            string switchPath, string switchText)
        {
            Mutants = mutants;
            ModifiedFiles = modifiedFiles;
            SwitchPath = switchPath;
            SwitchText = switchText;
        }

        /// <summary>Mutants in id order.</summary>
        public IReadOnlyList<MutantRecord> Mutants { get; }

        /// <summary>Rewritten sources in ordinal path order; files without changes are not listed.</summary>
        public IReadOnlyList<ModifiedFile> ModifiedFiles { get; }

        public string SwitchPath { get; }

        public string SwitchText { get; }
    }
}
