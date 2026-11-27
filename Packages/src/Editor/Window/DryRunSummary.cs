using System.Collections.Generic;

namespace UniMutation.Editor.Window
{
    /// <summary>
    /// What a dry run from the window found: how many mutants have each status, and the folder with its table.
    /// </summary>
    internal sealed class DryRunSummary
    {
        public DryRunSummary(string outputDirectory, IReadOnlyList<(string Status, int Count)> counts)
        {
            OutputDirectory = outputDirectory;
            Counts = counts;
        }

        public string OutputDirectory { get; }

        /// <summary>The statuses in ordinal order.</summary>
        public IReadOnlyList<(string Status, int Count)> Counts { get; }
    }
}
