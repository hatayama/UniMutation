using System.Collections.Generic;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// A source of the target that changed on the current branch.
    /// </summary>
    internal sealed class ChangedSource
    {
        public ChangedSource(string path, string? textBefore, IReadOnlyList<LineRangeRecord> changedLines)
        {
            Path = path;
            TextBefore = textBefore;
            ChangedLines = changedLines;
        }

        public string Path { get; }

        /// <summary>What it held where the branch left the revision, or null when it is new since then.</summary>
        public string? TextBefore { get; }

        /// <summary>The lines that are new or changed since then, in order, as the file is now. Empty when lines were only removed.</summary>
        public IReadOnlyList<LineRangeRecord> ChangedLines { get; }
    }
}
