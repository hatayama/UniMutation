using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Tells which of the target's sources changed on the current branch, according to git.
    /// </summary>
    internal static class ChangedSources
    {
        /// <summary>
        /// The files of <paramref name="sourceFiles"/> that differ from the commit where the current branch left
        /// <paramref name="revision"/>, in the order given. Changes that are not committed count, and so do files git
        /// does not track yet unless they are ignored. The result is empty when nothing changed.
        /// </summary>
        /// <exception cref="InvalidRequestException">Git cannot be started, or cannot compare with the revision.</exception>
        public static IReadOnlyList<string> Since(string revision, string asmdefDirectory, IReadOnlyList<string> sourceFiles)
        {
            // On a disk that ignores case, git can know a file by another case than the disk has. Comparing without case
            // can at most add a file; comparing with it would leave a changed one out without a word.
            HashSet<string> changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in SourceFolders(asmdefDirectory, sourceFiles))
            {
                string start = BranchStart(folder, revision);
                changed.UnionWith(Paths(folder, revision, "diff", "--name-only", "--relative", "-z", start));
                changed.UnionWith(Paths(folder, revision, "ls-files", "--others", "--exclude-standard", "-z"));
            }

            return sourceFiles.Where(file => changed.Contains(Path.GetFullPath(file))).ToList();
        }

        // Git is asked in the target's own folder, not in the project: the target can be a local package in another
        // repository. Assembly definition references add sources from other folders, which are asked one by one.
        private static IReadOnlyList<string> SourceFolders(string asmdefDirectory, IReadOnlyList<string> sourceFiles)
        {
            List<string> folders = new List<string> { Path.GetFullPath(asmdefDirectory) };
            IEnumerable<string> candidates = sourceFiles
                .Select(file => Path.GetDirectoryName(Path.GetFullPath(file))!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(folder => folder.Length);
            foreach (string candidate in candidates)
            {
                if (!folders.Any(folder => IsSameOrInside(candidate, folder)))
                {
                    folders.Add(candidate);
                }
            }

            return folders;
        }

        private static bool IsSameOrInside(string path, string folder)
        {
            return path == folder || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }

        // Comparing with the revision itself would also count what changed on its branch after this one left it.
        private static string BranchStart(string folder, string revision)
        {
            GitResult result = Git.Run(folder, "merge-base", revision, "HEAD");
            if (result.ExitCode == 1 && result.Error.Trim().Length == 0)
            {
                throw new InvalidRequestException(
                    "--since " + revision + ": it has no commit in common with HEAD. A shallow clone needs its whole history for this.");
            }

            return RequireSuccess(result, revision).Trim();
        }

        // The paths git prints are relative to the folder it runs in, and end with a NUL, which keeps git from quoting them.
        private static IEnumerable<string> Paths(string folder, string revision, params string[] arguments)
        {
            return RequireSuccess(Git.Run(folder, arguments), revision)
                .Split('\0', StringSplitOptions.RemoveEmptyEntries)
                .Select(path => Path.GetFullPath(Path.Combine(folder, path)));
        }

        private static string RequireSuccess(GitResult result, string revision)
        {
            if (result.ExitCode != 0)
            {
                throw new InvalidRequestException("--since " + revision + ": git exited " + result.ExitCode + ": " + result.Error.Trim());
            }

            return result.Output;
        }
    }
}
