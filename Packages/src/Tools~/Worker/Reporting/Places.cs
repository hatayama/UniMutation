using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Tells in the summary on which lines mutants are. In a run on the changes since a revision it also tells which of those lines
    /// changed: all the code of a changed member is mutated, and a look at a long one has to start somewhere.
    /// </summary>
    internal sealed class Places
    {
        private readonly bool onlyChanges;
        private readonly IReadOnlyDictionary<string, IReadOnlyList<LineRangeRecord>> changedLines;

        public Places(ReportInput input)
        {
            onlyChanges = input.Since.Length > 0;
            changedLines = input.Changes.Files.ToDictionary(file => file.RelativePath, file => Joined(file.Lines), StringComparer.Ordinal);
        }

        /// <summary>
        /// Whether the run is one on changes and no line of the mutant's code is among them.
        /// </summary>
        public bool IsUnchanged(MutantRecord mutant)
        {
            return onlyChanges && Changed(mutant.RelativePath, new[] { Range(mutant) }).Count == 0;
        }

        /// <summary>
        /// What to add to a mutant that is listed with the place where its code starts: which of its lines changed, such as
        /// " (only line 14 changed)", or that none did. Empty when all of them did and in a run that is not one on changes.
        /// </summary>
        public string Mark(MutantRecord mutant)
        {
            if (IsUnchanged(mutant))
            {
                return " (unchanged line)";
            }

            string only = OnlyChanged(mutant.RelativePath, new[] { Range(mutant) });
            return only.Length == 0 ? "" : " (" + only + ")";
        }

        /// <summary>
        /// The lines of <paramref name="mutants"/>, which are all in the file at <paramref name="relativePath"/>, such as
        /// "lines 12-40, 52; only line 14 changed".
        /// </summary>
        public string Lines(string relativePath, IEnumerable<MutantRecord> mutants)
        {
            IReadOnlyList<LineRangeRecord> lines = Joined(mutants.Select(Range));
            string only = OnlyChanged(relativePath, lines);
            return Describe(lines) + (only.Length == 0 ? "" : "; " + only);
        }

        private string OnlyChanged(string relativePath, IReadOnlyList<LineRangeRecord> lines)
        {
            if (!onlyChanges)
            {
                return "";
            }

            IReadOnlyList<LineRangeRecord> changed = Changed(relativePath, lines);
            if (changed.Count == 0)
            {
                return "none of these lines changed";
            }

            string text = Describe(changed);
            return text == Describe(lines) ? "" : "only " + text + " changed";
        }

        private IReadOnlyList<LineRangeRecord> Changed(string relativePath, IReadOnlyList<LineRangeRecord> lines)
        {
            return changedLines.TryGetValue(relativePath, out IReadOnlyList<LineRangeRecord>? changed)
                ? Common(lines, changed)
                : Array.Empty<LineRangeRecord>();
        }

        private static LineRangeRecord Range(MutantRecord mutant)
        {
            return new LineRangeRecord { Start = mutant.StartLine, End = mutant.EndLine };
        }

        // Joined where they overlap or follow each other, so that a method no test runs is one range and not one per statement.
        private static IReadOnlyList<LineRangeRecord> Joined(IEnumerable<LineRangeRecord> ranges)
        {
            List<LineRangeRecord> joined = new List<LineRangeRecord>();
            foreach (LineRangeRecord range in ranges.OrderBy(range => range.Start))
            {
                LineRangeRecord? last = joined.LastOrDefault();
                if (last != null && range.Start <= last.End + 1)
                {
                    last.End = Math.Max(last.End, range.End);
                    continue;
                }

                joined.Add(new LineRangeRecord { Start = range.Start, End = range.End });
            }

            return joined;
        }

        private static IReadOnlyList<LineRangeRecord> Common(IReadOnlyList<LineRangeRecord> first, IReadOnlyList<LineRangeRecord> second)
        {
            return first
                .SelectMany(one => second.Select(other => new LineRangeRecord { Start = Math.Max(one.Start, other.Start), End = Math.Min(one.End, other.End) }))
                .Where(range => range.Start <= range.End)
                .ToList();
        }

        private static string Describe(IReadOnlyList<LineRangeRecord> ranges)
        {
            bool oneLine = ranges.Count == 1 && ranges[0].Start == ranges[0].End;
            return (oneLine ? "line " : "lines ") +
                string.Join(", ", ranges.Select(range => range.Start == range.End ? $"{range.Start}" : $"{range.Start}-{range.End}"));
        }
    }
}
