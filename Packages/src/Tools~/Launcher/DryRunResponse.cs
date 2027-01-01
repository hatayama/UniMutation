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

        /// <summary>The worker's name for the changed files that are in no target.</summary>
        public const string OutsideProperty = "changedOutsideTargets";

        // A branch can change hundreds of files elsewhere, and the number of mutants has to stay in sight.
        private const int ShownFiles = 20;

        /// <summary>
        /// The lines about the changed C# files that are in no target, or none when there is no such file.
        /// </summary>
        public static IReadOnlyList<string> DescribeOutsideTargets(string path)
        {
            using JsonDocument response = JsonDocument.Parse(File.ReadAllText(path));
            List<string> files = response.RootElement.GetProperty(OutsideProperty).EnumerateArray().Select(file => file.GetString()!).ToList();
            List<string> lines = new List<string>();
            if (files.Count == 0)
            {
                return lines;
            }

            lines.Add("changed C# files that are in no target, so they have no mutants: " + files.Count);
            lines.AddRange(files.Take(ShownFiles).Select(file => "  " + file));
            if (files.Count > ShownFiles)
            {
                lines.Add("  and " + (files.Count - ShownFiles) + " more, in " + path);
            }

            return lines;
        }
    }
}
