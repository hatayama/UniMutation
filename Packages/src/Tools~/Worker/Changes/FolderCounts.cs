using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Sums up a long list of files by their folders, so that one can see at a glance where they are.
    /// </summary>
    internal static class FolderCounts
    {
        /// <summary>
        /// The folders of <paramref name="files"/>, whose paths have '/', with the number of files in each, those with the most
        /// first. Each file counts once, in the deepest folder of the list that it is in. When there are more than <paramref name="limit"/>, all are cut to the same depth at which there are not, and at
        /// least to the first folder of each path. Files in no folder are in ".".
        /// </summary>
        public static FolderRecord[] Of(IReadOnlyCollection<string> files, int limit)
        {
            List<string[]> folders = files.Select(file => file.Split('/')).Select(parts => parts.Take(parts.Length - 1).ToArray()).ToList();
            int depth = folders.Select(parts => parts.Length).DefaultIfEmpty(0).Max();
            List<FolderRecord> counts = AtDepth(folders, depth);
            while (counts.Count > limit && depth > 1)
            {
                depth--;
                counts = AtDepth(folders, depth);
            }

            return counts.OrderByDescending(folder => folder.Files).ThenBy(folder => folder.Path, StringComparer.Ordinal).ToArray();
        }

        private static List<FolderRecord> AtDepth(IEnumerable<string[]> folders, int depth)
        {
            return folders
                .GroupBy(parts => parts.Length == 0 ? "." : string.Join("/", parts.Take(depth)), StringComparer.Ordinal)
                .Select(folder => new FolderRecord { Path = folder.Key, Files = folder.Count() })
                .ToList();
        }
    }
}
