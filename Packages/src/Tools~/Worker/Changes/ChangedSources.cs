using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Tells which of the target's sources changed on the current branch, and what they held before, according to git.
    /// </summary>
    internal static class ChangedSources
    {
        /// <summary>
        /// The files of <paramref name="sourceFiles"/> that differ from the commit where the current branch left
        /// <paramref name="revision"/>, in the order given. Changes that are not committed count, and so do files git
        /// does not track yet unless they are ignored. The result is empty when nothing changed. A file that was renamed is
        /// compared with what it was under its old name.
        /// </summary>
        /// <exception cref="InvalidRequestException">Git cannot be started, or cannot compare with the revision.</exception>
        public static IReadOnlyList<ChangedSource> Since(string revision, string asmdefDirectory, IReadOnlyList<string> sourceFiles)
        {
            // On a disk that ignores case, git can know a file by another case than the disk has. Comparing without case
            // can at most add a file; comparing with it would leave a changed one out without a word.
            Dictionary<string, string?> textsBefore = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> wanted = sourceFiles.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in SourceFolders(asmdefDirectory, sourceFiles))
            {
                string start = BranchStart(folder, revision);
                foreach ((string path, string? pathBefore) in Differing(folder, revision, start).Where(file => wanted.Contains(FullPath(folder, file.Path))))
                {
                    textsBefore[FullPath(folder, path)] = pathBefore == null ? null : TextAt(folder, revision, start, pathBefore);
                }

                foreach (string path in Output(folder, revision, "ls-files", "--others", "--exclude-standard", "-z"))
                {
                    textsBefore[FullPath(folder, path)] = null;
                }
            }

            return sourceFiles
                .Where(file => textsBefore.ContainsKey(Path.GetFullPath(file)))
                .Select(file => new ChangedSource(file, textsBefore[Path.GetFullPath(file)]))
                .ToList();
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

        // The tracked files that differ, with their path at the start, or null for a file that was not there. Both are relative to
        // the folder.
        private static IEnumerable<(string Path, string? PathBefore)> Differing(string folder, string revision, string start)
        {
            // Each file is its status, such as "M", and its path; a renamed or copied one ("R090") has its old path in between.
            Queue<string> fields = new Queue<string>(
                Output(folder, revision, "diff", "--name-status", "--find-renames", "--relative", "-z", start));
            while (fields.Count > 0)
            {
                char status = fields.Dequeue()[0];
                string first = fields.Dequeue();
                yield return status switch
                {
                    'R' or 'C' => (fields.Dequeue(), first),
                    'A' => (first, null),
                    _ => (first, first),
                };
            }
        }

        // The file as it is stored, without what git's configuration does to a file that it shows or checks out.
        private static string TextAt(string folder, string revision, string start, string path)
        {
            return RequireSuccess(Git.Run(folder, "cat-file", "blob", start + ":./" + path), revision);
        }

        private static string FullPath(string folder, string path)
        {
            return Path.GetFullPath(Path.Combine(folder, path));
        }

        // The paths git prints are relative to the folder it runs in, and end with a NUL, which keeps git from quoting them.
        private static IEnumerable<string> Output(string folder, string revision, params string[] arguments)
        {
            return RequireSuccess(Git.Run(folder, arguments), revision).Split('\0', StringSplitOptions.RemoveEmptyEntries);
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
