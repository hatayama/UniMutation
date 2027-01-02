using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// What changed since the revision of a run. Empty without a revision. Paths are relative to the project, with '/'. The field
    /// names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class ChangesData
    {
        /// <summary>The changed sources of the targets.</summary>
        public ChangedFileData[] files = Array.Empty<ChangedFileData>();

        /// <summary>The other changed C# files in the targets' repositories, without those of the tests.</summary>
        public string[] outsideTargets = Array.Empty<string>();

        /// <summary>The folders of those, when there are too many files to name them in a report. Empty otherwise.</summary>
        public FolderData[] outsideFolders = Array.Empty<FolderData>();
    }

    /// <summary>
    /// A source that changed, and its lines that are new or changed.
    /// </summary>
    [Serializable]
    internal sealed class ChangedFileData
    {
        public string relativePath = "";

        public LineRangeData[] lines = Array.Empty<LineRangeData>();
    }

    /// <summary>
    /// Lines that follow each other, by their 1-based numbers. Both ends are part of it.
    /// </summary>
    [Serializable]
    internal sealed class LineRangeData
    {
        public int start;

        public int end;
    }

    /// <summary>
    /// A folder and the number of files in it, with those below it that are in no other folder of the list.
    /// </summary>
    [Serializable]
    internal sealed class FolderData
    {
        public string path = "";

        public int files;
    }
}
