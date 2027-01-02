using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UniMutation.Launcher
{
    /// <summary>
    /// What the worker answered in a dry run (dry-run.json), as far as the table of mutants does not hold it.
    /// </summary>
    internal static class DryRunResponse
    {
        public const string FileName = "dry-run.json";

        /// <summary>The worker's name for what changed since the revision.</summary>
        public const string ChangesProperty = "changes";

        /// <summary>In there, the changed files that are in no target.</summary>
        public const string OutsideProperty = "outsideTargets";

        /// <summary>In there, the folders of those files, when they are too many to name.</summary>
        public const string FoldersProperty = "outsideFolders";

        /// <summary>The path of such a folder.</summary>
        public const string FolderPathProperty = "path";

        /// <summary>The number of files in it.</summary>
        public const string FolderFilesProperty = "files";

        /// <summary>
        /// The lines about the changed C# files that are in no target, or none when there is no such file.
        /// </summary>
        public static IReadOnlyList<string> DescribeOutsideTargets(string path)
        {
            using JsonDocument response = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement changes = response.RootElement.GetProperty(ChangesProperty);
            List<string> files = changes.GetProperty(OutsideProperty).EnumerateArray().Select(file => file.GetString()!).ToList();
            List<string> folders = changes.GetProperty(FoldersProperty).EnumerateArray()
                .Select(folder => folder.GetProperty(FolderPathProperty).GetString() + ": " + folder.GetProperty(FolderFilesProperty).GetInt32())
                .ToList();
            List<string> lines = new List<string>();
            if (files.Count == 0)
            {
                return lines;
            }

            lines.Add("changed C# files that are in no target, so they have no mutants: " + files.Count);
            lines.AddRange((folders.Count > 0 ? folders : files).Select(place => "  " + place));
            if (folders.Count > 0)
            {
                lines.Add("  all of them are in " + path);
            }

            return lines;
        }
    }
}
