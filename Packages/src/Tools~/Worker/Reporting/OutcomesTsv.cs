using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Writes the mutants as a tab-separated table with a fixed set of 12 columns, one mutant per line, for scripts
    /// that compare runs by column number.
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
            Write(path, mutants.OrderBy(mutant => mutant.Id).Select(mutant => Row(mutant, "", "", mutant.StatusReason, "")));
        }

        /// <summary>
        /// Writes the mutants after a run: the runner's outcome (empty when the mutant did not run), the status the
        /// report shows, its reason, and how many tests detected the mutant.
        /// </summary>
        public static void WriteOutcomes(string path, IReadOnlyCollection<ReportedMutant> mutants)
        {
            Write(path, mutants.OrderBy(mutant => mutant.Mutant.Id).Select(mutant => Row(
                mutant.Mutant,
                mutant.Result?.Outcome ?? "",
                mutant.Reported.Status,
                mutant.Reported.StatusReason,
                mutant.Reported.KilledBy.Count.ToString())));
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

        private static void Write(string path, IEnumerable<string[]> rows)
        {
            StringBuilder builder = new StringBuilder();
            AppendLine(builder, Header);
            foreach (string[] row in rows)
            {
                AppendLine(builder, row);
            }

            File.WriteAllText(path, builder.ToString());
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
    }
}
