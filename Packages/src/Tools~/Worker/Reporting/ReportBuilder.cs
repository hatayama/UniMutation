using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Workspace;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Entry point of reporting: turns a run's results into the report files in one output folder.
    /// </summary>
    internal static class ReportBuilder
    {
        public const string JsonFileName = "mutation-report.json";
        public const string HtmlFileName = "mutation-report.html";
        public const string SummaryFileName = "summary.md";
        public const string OutcomesFileName = "outcomes.tsv";

        /// <summary>
        /// Writes the reports for <paramref name="input"/> into <paramref name="outputDir"/>, creating it if needed.
        /// Sources are shown with their original text: from the session's backups while <paramref name="manifestPath"/>
        /// exists, otherwise from where they are.
        /// </summary>
        /// <exception cref="InvalidReportInputException">The results contradict themselves or the generation.</exception>
        /// <exception cref="InvalidManifestException">The manifest cannot be trusted.</exception>
        public static void Write(ReportInput input, string manifestPath, string outputDir)
        {
            IReadOnlyList<ReportedMutant> mutants = Combine(input);
            IReadOnlyDictionary<string, string> sources = ReadSources(input.Mutants, SessionWorkspace.BackupPaths(manifestPath));
            // Every report is built before the first is written, so a failure leaves no partial set behind.
            string json = StrykerJsonReport.Build(input, mutants, sources);
            string html = HtmlReport.Build(json);
            string summary = MarkdownSummary.Build(input, mutants);
            string outcomes = OutcomesTsv.FormatOutcomes(mutants);
            Directory.CreateDirectory(outputDir);
            File.WriteAllText(Path.Combine(outputDir, JsonFileName), json);
            File.WriteAllText(Path.Combine(outputDir, HtmlFileName), html);
            File.WriteAllText(Path.Combine(outputDir, SummaryFileName), summary);
            File.WriteAllText(Path.Combine(outputDir, OutcomesFileName), outcomes);
        }

        // Every result must belong to exactly one mutant, and every mutant to one id, before anything is written.
        private static IReadOnlyList<ReportedMutant> Combine(ReportInput input)
        {
            IGrouping<int, MutantRecord>? duplicate = input.Mutants
                .GroupBy(mutant => mutant.Id)
                .FirstOrDefault(group => group.Count() > 1);
            if (duplicate != null)
            {
                throw new InvalidReportInputException("Mutant " + duplicate.Key + " is listed more than once.");
            }

            Dictionary<int, MutantResultRecord> results = new Dictionary<int, MutantResultRecord>();
            HashSet<int> ids = input.Mutants.Select(mutant => mutant.Id).ToHashSet();
            foreach (MutantResultRecord result in input.Results)
            {
                if (!ids.Contains(result.Id))
                {
                    throw new InvalidReportInputException("There is a result for mutant " + result.Id + ", which was not generated.");
                }

                if (!results.TryAdd(result.Id, result))
                {
                    throw new InvalidReportInputException("Mutant " + result.Id + " has more than one result.");
                }
            }

            return input.Mutants
                .OrderBy(mutant => mutant.Id)
                .Select(mutant =>
                {
                    MutantResultRecord? result = results.TryGetValue(mutant.Id, out MutantResultRecord? found) ? found : null;
                    return new ReportedMutant(mutant, result, OutcomeMapping.Map(mutant, result));
                })
                .ToList();
        }

        private static IReadOnlyDictionary<string, string> ReadSources(
            IReadOnlyList<MutantRecord> mutants, IReadOnlyDictionary<string, string> backupPaths)
        {
            Dictionary<string, string> sources = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (MutantRecord mutant in mutants)
            {
                if (sources.ContainsKey(mutant.RelativePath))
                {
                    continue;
                }

                string path = backupPaths.TryGetValue(mutant.FilePath, out string? backupPath) ? backupPath : mutant.FilePath;
                sources[mutant.RelativePath] = SourceText.Decode(File.ReadAllBytes(path));
            }

            return sources;
        }
    }
}
