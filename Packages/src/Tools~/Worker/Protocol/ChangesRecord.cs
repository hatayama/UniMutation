using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// What changed since the revision of a run. Empty without a revision. Paths are relative to the project, with '/'.
    /// </summary>
    internal sealed class ChangesRecord
    {
        /// <summary>The changed sources of the targets.</summary>
        public ChangedFileRecord[] Files { get; set; } = Array.Empty<ChangedFileRecord>();

        /// <summary>The other changed C# files in the targets' repositories, without those of the tests.</summary>
        public string[] OutsideTargets { get; set; } = Array.Empty<string>();

        /// <summary>
        /// The folders of <see cref="OutsideTargets"/>, those with the most files first, when there are too many files to name them
        /// in a report. Empty otherwise.
        /// </summary>
        public FolderRecord[] OutsideFolders { get; set; } = Array.Empty<FolderRecord>();
    }

    /// <summary>
    /// A source that changed, and where.
    /// </summary>
    internal sealed class ChangedFileRecord
    {
        public string RelativePath { get; set; } = "";

        /// <summary>The lines that are new or changed, in order, as the file is now. Empty when lines were only removed.</summary>
        public LineRangeRecord[] Lines { get; set; } = Array.Empty<LineRangeRecord>();
    }

    /// <summary>
    /// Lines that follow each other, by their 1-based numbers. Both ends are part of it.
    /// </summary>
    internal sealed class LineRangeRecord
    {
        public int Start { get; set; }

        public int End { get; set; }
    }

    /// <summary>
    /// A folder and the number of files in it, with those below it that are in no other folder of the list.
    /// </summary>
    internal sealed class FolderRecord
    {
        public string Path { get; set; } = "";

        public int Files { get; set; }
    }
}
