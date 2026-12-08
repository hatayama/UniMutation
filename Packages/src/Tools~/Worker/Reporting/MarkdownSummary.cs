using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Writes a short Markdown summary of a run: the counts and score, the tests worth a second look, and the
    /// mutants that need attention. A run that only looked for useless tests has just the tests and the errors.
    /// </summary>
    internal static class MarkdownSummary
    {
        private static readonly string[] CountedStatuses =
        {
            OutcomeMapping.Killed, OutcomeMapping.Survived, OutcomeMapping.NoCoverage, OutcomeMapping.Timeout,
            OutcomeMapping.RuntimeError, OutcomeMapping.CompileError, OutcomeMapping.Ignored, OutcomeMapping.Pending,
        };

        public static string Build(ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("# UniMutation report\n\n");
            builder.Append(input.TargetAssemblies.Length == 1 ? "- Target assembly: " : "- Target assemblies: ")
                .Append(string.Join(", ", input.TargetAssemblies.Select(InlineCode))).Append('\n');
            builder.Append("- Unity: ").Append(input.UnityVersion).Append('\n');
            if (input.TestFilters.Length > 0)
            {
                builder.Append("- Only the tests that match: ").Append(string.Join(", ", input.TestFilters.Select(InlineCode))).Append('\n');
            }

            bool onlyChanges = input.Since.Length > 0;
            if (onlyChanges)
            {
                builder.Append("- Only the files changed since: ").Append(InlineCode(input.Since)).Append('\n');
            }

            if (input.Exclude.Length > 0)
            {
                builder.Append("- Files that match were not mutated: ").Append(InlineCode(input.Exclude)).Append('\n');
            }

            if (input.FindUselessTests)
            {
                AppendSearch(builder, input, mutants);
                AppendFailingTests(builder, input);
                AppendUndetectingTests(builder, input, mutants);
                AppendErrors(builder, mutants);
                return builder.ToString();
            }

            builder.Append('\n');
            AppendCounts(builder, mutants);
            AppendFailingTests(builder, input);
            if (onlyChanges)
            {
                // The tests that detected no mutant are not listed: most of them test the files that were not mutated,
                // and the list would read as tests to remove.
                AppendSection(builder, "## Changed files", input.ChangedFiles.Select(file => "- " + InlineCode(file)));
            }
            else
            {
                AppendUndetectingTests(builder, input, mutants);
            }

            AppendSection(builder, "## Tests that are the only detector of a mutant", OnlyDetectors(mutants));
            AppendSection(builder, "## Survived mutants", mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.Survived)
                .Select(mutant => "- " + InlineCode(mutant.Mutant.RelativePath + ":" + mutant.Mutant.StartLine + ":" + mutant.Mutant.StartColumn) +
                    " " + mutant.Mutant.MutatorName + ": " + InlineCode(mutant.Mutant.OriginalText) + " → " + InlineCode(mutant.Mutant.Replacement)));
            AppendSection(builder, "## Code no test runs", UnreachedFiles(mutants));
            AppendErrors(builder, mutants);
            return builder.ToString();
        }

        // No score: a test that has failed once is not used again, so most mutants never meet the tests that detect them.
        private static void AppendSearch(StringBuilder builder, ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            HashSet<string> detectors = Detectors(mutants);
            List<TestRecord> tests = input.Tests.Where(test => !test.FailedWithoutMutants).ToList();
            builder.Append("- Looked only for useless tests: ").Append(tests.Count(test => detectors.Contains(test.FullName)))
                .Append(" of ").Append(tests.Count).Append(" tests failed with one of the ")
                .Append(mutants.Count(mutant => mutant.Result != null)).Append(" mutants that ran\n\n");
        }

        private static void AppendErrors(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            AppendSection(builder, "## Timeout and runtime errors", mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.Timeout || mutant.Reported.Status == OutcomeMapping.RuntimeError)
                .Select(mutant => "- " + mutant.Mutant.Id + " " + mutant.Reported.Status + ": " + OneLine(mutant.Reported.StatusReason)));
        }

        private static void AppendCounts(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            builder.Append("| Status | Count |\n|---|---:|\n");
            foreach (string status in CountedStatuses)
            {
                builder.Append("| ").Append(status).Append(" | ").Append(Count(mutants, status)).Append(" |\n");
            }

            int detected = Count(mutants, OutcomeMapping.Killed) + Count(mutants, OutcomeMapping.Timeout);
            int scored = detected + Count(mutants, OutcomeMapping.Survived) + Count(mutants, OutcomeMapping.NoCoverage);
            string score = scored == 0
                ? "n/a"
                : (100.0 * detected / scored).ToString("F1", CultureInfo.InvariantCulture) + "%";
            builder.Append("\nMutation score: ").Append(score).Append(" ((Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage))\n\n");
        }

        // Only when there are any: the other sections are results of every run, and this one is a problem to look into.
        private static void AppendFailingTests(StringBuilder builder, ReportInput input)
        {
            List<string> failing = input.Tests
                .Where(test => test.FailedWithoutMutants)
                .Select(test => test.FullName)
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            if (failing.Count > 0)
            {
                AppendSection(builder, "## Tests left out because they fail without mutants", failing.Select(name => "- " + InlineCode(name)));
            }
        }

        // Candidates to remove: tests that passed although the code they run was broken. The tests that run none of the
        // mutated code are apart, since they had nothing to detect and may well test another assembly.
        private static void AppendUndetectingTests(StringBuilder builder, ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            HashSet<string> detectors = Detectors(mutants);
            List<TestRecord> undetecting = input.Tests
                .Where(test => !test.FailedWithoutMutants && !detectors.Contains(test.FullName))
                .GroupBy(test => test.FullName, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(test => test.FullName, StringComparer.Ordinal)
                .ToList();
            AppendSection(builder, "## Tests that detected no mutant", undetecting
                .Where(test => test.Reached > 0)
                .Select(test => "- " + InlineCode(test.FullName) + ": passed with " + test.Tried + " of the " + test.Reached + " mutants it reaches"));
            AppendSection(builder, "## Tests that failed only when the code threw, logged an error or hung", UncheckingTests(input, mutants));
            AppendSection(builder, "## Tests that run no mutated code", undetecting
                .Where(test => test.Reached == 0)
                .Select(test => "- " + InlineCode(test.FullName)));
        }

        // They may check nothing, because any test that runs the code fails when it throws.
        private static IEnumerable<string> UncheckingTests(ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            HashSet<string> checking = Detected(mutants)
                .SelectMany(mutant => mutant.Result?.FailedByCheck ?? Array.Empty<string>())
                .ToHashSet(StringComparer.Ordinal);
            ILookup<string, TestRecord> tests = input.Tests.Where(test => !test.FailedWithoutMutants).ToLookup(test => test.FullName, StringComparer.Ordinal);
            return Detected(mutants)
                .SelectMany(mutant => mutant.Reported.KilledBy.Distinct())
                .Where(name => !checking.Contains(name) && tests.Contains(name))
                .GroupBy(name => name, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": failed with " + group.Count() + " of the " + tests[group.Key].First().Reached + " mutants it reaches");
        }

        private static HashSet<string> Detectors(IReadOnlyList<ReportedMutant> mutants)
        {
            return Detected(mutants).SelectMany(mutant => mutant.Reported.KilledBy).ToHashSet(StringComparer.Ordinal);
        }

        // Reasons to keep a test: the mutants nothing else detected.
        private static IEnumerable<string> OnlyDetectors(IReadOnlyList<ReportedMutant> mutants)
        {
            return Detected(mutants)
                .Where(mutant => mutant.Reported.KilledBy.Count == 1)
                .GroupBy(mutant => mutant.Reported.KilledBy[0], StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": " +
                    string.Join(", ", group.Select(mutant => mutant.Mutant.Id).OrderBy(id => id)));
        }

        // Per file, not per mutant: what is missing is a test of the code, and the single changes to it add nothing.
        private static IEnumerable<string> UnreachedFiles(IReadOnlyList<ReportedMutant> mutants)
        {
            return mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.NoCoverage)
                .GroupBy(mutant => mutant.Mutant.RelativePath, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": " + group.Count() + " mutant(s)");
        }

        private static IEnumerable<ReportedMutant> Detected(IReadOnlyList<ReportedMutant> mutants)
        {
            return mutants.Where(mutant =>
                mutant.Reported.Status == OutcomeMapping.Killed || mutant.Reported.Status == OutcomeMapping.Timeout);
        }

        private static int Count(IReadOnlyList<ReportedMutant> mutants, string status)
        {
            return mutants.Count(mutant => mutant.Reported.Status == status);
        }

        private static void AppendSection(StringBuilder builder, string heading, IEnumerable<string> lines)
        {
            List<string> items = lines.ToList();
            builder.Append(heading).Append("\n\n");
            builder.Append(items.Count == 0 ? "None." : string.Join("\n", items)).Append("\n\n");
        }

        // A line break would end the list item it is written in, so each becomes a space.
        private static string OneLine(string text)
        {
            return text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        }

        // A code span ends at the first run of backticks as long as its fence, so the fence is one longer than the
        // longest run inside.
        private static string InlineCode(string text)
        {
            string flat = OneLine(text);
            int longestRun = 0;
            int run = 0;
            foreach (char character in flat)
            {
                run = character == '`' ? run + 1 : 0;
                longestRun = Math.Max(longestRun, run);
            }

            string fence = new string('`', longestRun + 1);
            string padding = longestRun > 0 ? " " : "";
            return fence + padding + flat + padding + fence;
        }
    }
}
