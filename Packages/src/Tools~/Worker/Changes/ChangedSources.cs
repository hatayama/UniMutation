using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Tells which sources changed on the current branch, in a target or elsewhere, and what those of a target held before,
    /// according to git.
    /// </summary>
    internal static class ChangedSources
    {
        // The head of a part of a diff, such as "@@ -12,0 +13,2 @@": where the lines were, and where they are now. A count of 1 is
        // left out. The lines of the files themselves never start like this, because each has a sign of its own in front.
        private static readonly Regex DiffPart = new Regex(
            @"^@@ -\d+(,\d+)? \+(?<start>\d+)(,(?<count>\d+))? @@", RegexOptions.CultureInvariant | RegexOptions.Multiline);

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
            Dictionary<string, (string? TextBefore, IReadOnlyList<LineRangeRecord> Lines)> changes =
                new Dictionary<string, (string? TextBefore, IReadOnlyList<LineRangeRecord> Lines)>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> wanted = sourceFiles.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in SourceFolders(asmdefDirectory, sourceFiles))
            {
                string start = BranchStart(folder, revision);
                foreach ((string path, string? pathBefore) in Differing(folder, revision, start).Where(file => wanted.Contains(FullPath(folder, file.Path))))
                {
                    changes[FullPath(folder, path)] = pathBefore == null
                        ? (null, AllLines(FullPath(folder, path)))
                        : (TextAt(folder, revision, start, pathBefore), ChangedLines(folder, revision, start, pathBefore, path));
                }

                foreach (string path in New(folder, revision).Select(path => FullPath(folder, path)).Where(wanted.Contains))
                {
                    changes[path] = (null, AllLines(path));
                }
            }

            return sourceFiles
                .Where(file => changes.ContainsKey(Path.GetFullPath(file)))
                .Select(file => (File: file, Change: changes[Path.GetFullPath(file)]))
                .Select(source => new ChangedSource(source.File, source.Change.TextBefore, source.Change.Lines))
                .ToList();
        }

        private static IReadOnlyList<LineRangeRecord> AllLines(string file)
        {
            return new[] { ReadLines(file).All() };
        }

        /// <summary>
        /// The C# files that changed since then, as for <see cref="Since"/>, anywhere in the repositories of the targets in
        /// <paramref name="asmdefDirectories"/> but are not among <paramref name="knownFiles"/>. Absolute paths in ordinal order.
        /// Files that are gone are left out. So are those of a repository that a symbolic link leads to.
        /// </summary>
        /// <exception cref="InvalidRequestException">Git cannot be started, or cannot compare with the revision.</exception>
        public static IReadOnlyList<string> OutsideTargets(
            string revision, IReadOnlyList<string> asmdefDirectories, IReadOnlyList<string> knownFiles)
        {
            HashSet<string> known = knownFiles.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            SortedSet<string> changed = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string folder in asmdefDirectories.Select(folder => RepositoryOf(folder, revision)).OfType<string>().Distinct(StringComparer.Ordinal))
            {
                changed.UnionWith(Differing(folder, revision, BranchStart(folder, revision))
                    .Select(file => file.Path)
                    .Concat(New(folder, revision))
                    .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .Select(path => FullPath(folder, path))
                    .Where(path => !known.Contains(path) && File.Exists(path)));
            }

            return changed.ToList();
        }

        // The top folder of the repository, with a path that starts as the folder's own, so that the paths below it can be compared
        // with those Unity knows. Git itself names it with every symbolic link resolved. Null when such a link leads into the
        // repository, because the folders above the link are not those of the repository.
        private static string? RepositoryOf(string folder, string revision)
        {
            string up = RequireSuccess(Git.Run(folder, "rev-parse", "--show-cdup"), revision).Trim();
            string top = Path.TrimEndingDirectorySeparator(FullPath(folder, up));
            GitResult reached = Git.Run(top, "rev-parse", "--show-toplevel");
            return reached.ExitCode == 0 && reached.Output == RequireSuccess(Git.Run(folder, "rev-parse", "--show-toplevel"), revision) ? top : null;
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

        // The tracked files that differ and are still there, with their path at the start, or null for a file that was not there. Both
        // are relative to the folder.
        private static IEnumerable<(string Path, string? PathBefore)> Differing(string folder, string revision, string start)
        {
            // Each file is its status, such as "M", and its path; a renamed or copied one ("R090") has its old path in between.
            Queue<string> fields = new Queue<string>(
                Output(folder, revision, "diff", "--name-status", "--find-renames", "--diff-filter=d", "--relative", "-z", start));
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

        // The files that git does not track yet and does not ignore, relative to the folder.
        private static IEnumerable<string> New(string folder, string revision)
        {
            return Output(folder, revision, "ls-files", "--others", "--exclude-standard", "-z");
        }

        // The file as it is stored, without what git's configuration does to a file that it shows or checks out.
        private static string TextAt(string folder, string revision, string start, string path)
        {
            return RequireSuccess(Git.Run(folder, "cat-file", "blob", start + ":./" + path), revision);
        }

        // Of the file as it is on the disk. Line ends do not count, because only git's configuration may have changed them. The user's
        // own ways to show a diff would hide the heads of its parts, or join parts with the lines between them.
        private static IReadOnlyList<LineRangeRecord> ChangedLines(string folder, string revision, string start, string pathBefore, string path)
        {
            string diff = RequireSuccess(
                Git.Run(folder, "diff", "--unified=0", "--inter-hunk-context=0", "--ignore-cr-at-eol", "--text", "--no-color", "--no-ext-diff",
                    "--no-textconv", start + ":./" + pathBefore, "--", path),
                revision);
            GitLines lines = ReadLines(FullPath(folder, path));
            return DiffPart.Matches(diff)
                .Select(part => (
                    Start: int.Parse(part.Groups["start"].Value, CultureInfo.InvariantCulture),
                    Count: part.Groups["count"].Success ? int.Parse(part.Groups["count"].Value, CultureInfo.InvariantCulture) : 1))
                .Where(part => part.Count > 0)
                .Select(part => lines.Range(part.Start, part.Count))
                .ToList();
        }

        private static GitLines ReadLines(string file)
        {
            return new GitLines(SourceText.Decode(File.ReadAllBytes(file)));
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
