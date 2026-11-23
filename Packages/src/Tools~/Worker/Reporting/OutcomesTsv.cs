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
            StringBuilder builder = new StringBuilder();
            AppendLine(builder, Header);
            foreach (MutantRecord mutant in mutants.OrderBy(mutant => mutant.Id))
            {
                AppendLine(builder, new[]
                {
                    mutant.Id.ToString(), mutant.RelativePath, mutant.StartLine.ToString(), mutant.StartColumn.ToString(),
                    mutant.MutatorName, mutant.OriginalText, mutant.Replacement, mutant.Status, "", "", mutant.StatusReason, "",
                });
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
