using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The table of mutants a dry run writes (dry-run.tsv), as the one line the launcher shows for it.
    /// </summary>
    internal static class DryRunTable
    {
        public const string FileName = "dry-run.tsv";

        /// <summary>The column of the table with the status of each mutant, which the worker names.</summary>
        public const string StatusColumn = "catalogStatus";

        /// <summary>
        /// The number of mutants in the table at <paramref name="path"/> and how many have each status, in the window's
        /// order (by status name), such as "34 (CompileError 2, Ignored 1, Pending 31)".
        /// </summary>
        /// <exception cref="InvalidDataException">The table has no status column.</exception>
        public static string Describe(string path)
        {
            if (!File.Exists(path))
            {
                return "unknown, " + path + " is missing";
            }

            string[] lines = File.ReadAllLines(path);
            if (lines.Length == 0)
            {
                return "unknown, " + path + " is empty";
            }

            int column = Array.IndexOf(lines[0].Split('\t'), StatusColumn);
            if (column < 0)
            {
                throw new InvalidDataException(path + " has no " + StatusColumn + " column.");
            }

            List<string> statuses = lines.Skip(1)
                .Where(line => line.Length > 0)
                .Select(line => line.Split('\t')[column])
                .ToList();
            if (statuses.Count == 0)
            {
                return "0";
            }

            IEnumerable<string> counts = statuses
                .GroupBy(status => status)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => group.Key + " " + group.Count());
            return statuses.Count + " (" + string.Join(", ", counts) + ")";
        }
    }
}
