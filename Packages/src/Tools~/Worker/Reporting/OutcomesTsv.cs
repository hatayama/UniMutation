using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Writes the mutants as a tab-separated table with a fixed set of 12 columns, one mutant per line, for scripts
    /// that compare runs by column number, and reads such a table of an earlier run.
    /// </summary>
    internal static class OutcomesTsv
    {
        private static readonly string[] Header =
        {
            "id", "relativePath", "startLine", "startColumn", "mutatorName", "originalText", "replacement",
            "catalogStatus", "outcome", "reportStatus", "statusReason", "killedByCount",
        };

        /// <summary>
        /// Writes the generation's view of the mutants, before any run: the outcome, report status and killed-by count
        /// columns are empty, and the status reason is the catalog's.
        /// </summary>
        public static void WriteCatalog(string path, IReadOnlyCollection<MutantRecord> mutants)
        {
            File.WriteAllText(path, Format(mutants.OrderBy(mutant => mutant.Id).Select(mutant => Row(mutant, "", "", mutant.StatusReason, ""))));
        }

        /// <summary>
        /// Formats the mutants after a run: the runner's outcome (empty when the mutant did not run), the status the
        /// report shows, its reason, and how many tests detected the mutant.
        /// </summary>
        public static string FormatOutcomes(IReadOnlyCollection<ReportedMutant> mutants)
        {
            return Format(mutants.OrderBy(mutant => mutant.Mutant.Id).Select(mutant => Row(
                mutant.Mutant,
                mutant.Result?.Outcome ?? "",
                mutant.Reported.Status,
                mutant.Reported.StatusReason,
                mutant.Reported.KilledBy.Count.ToString())));
        }

        /// <summary>
        /// Reads the mutants of <paramref name="text"/>, a table as <see cref="FormatOutcomes"/> writes it, with where they were,
        /// what they changed and the status the report showed. Returns null when it is no such table.
        /// </summary>
        public static IReadOnlyList<ReportedMutant>? ParseOrNull(string text)
        {
            string[][] rows = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('\t')).ToArray();
            if (rows.Length == 0 || !rows[0].SequenceEqual(Header) || rows.Any(row => row.Length != Header.Length))
            {
                return null;
            }

            List<ReportedMutant> mutants = new List<ReportedMutant>();
            foreach (string[] row in rows.Skip(1))
            {
                if (!int.TryParse(row[0], out int id) || !int.TryParse(row[2], out int line) || !int.TryParse(row[3], out int column))
                {
                    return null;
                }

                MutantRecord mutant = new MutantRecord
                {
                    Id = id,
                    RelativePath = Unescape(row[1]),
                    StartLine = line,
                    StartColumn = column,
                    MutatorName = Unescape(row[4]),
                    OriginalText = Unescape(row[5]),
                    Replacement = Unescape(row[6]),
                    Status = Unescape(row[7]),
                };
                mutants.Add(new ReportedMutant(mutant, null, new ReportedStatus(Unescape(row[9]), Unescape(row[10]), Array.Empty<string>())));
            }

            return mutants;
        }

        private static string[] Row(MutantRecord mutant, string outcome, string reportStatus, string statusReason, string killedByCount)
        {
            return new[]
            {
                mutant.Id.ToString(), mutant.RelativePath, mutant.StartLine.ToString(), mutant.StartColumn.ToString(),
                mutant.MutatorName, mutant.OriginalText, mutant.Replacement, mutant.Status, outcome, reportStatus,
                statusReason, killedByCount,
            };
        }

        private static string Format(IEnumerable<string[]> rows)
        {
            StringBuilder builder = new StringBuilder();
            AppendLine(builder, Header);
            foreach (string[] row in rows)
            {
                AppendLine(builder, row);
            }

            return builder.ToString();
        }

        private static void AppendLine(StringBuilder builder, IEnumerable<string> values)
        {
            builder.Append(string.Join("\t", values.Select(Escape))).Append('\n');
        }

        // The backslash goes first so the escapes added after it are not escaped again.
        private static string Escape(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        // One character after the other: replacing the escapes in turn would take an escaped backslash in front of an n for a
        // line break.
        private static string Unescape(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] != '\\' || i + 1 == value.Length)
                {
                    builder.Append(value[i]);
                    continue;
                }

                i++;
                builder.Append(value[i] switch
                {
                    't' => '\t',
                    'n' => '\n',
                    'r' => '\r',
                    _ => value[i],
                });
            }

            return builder.ToString();
        }
    }
}
