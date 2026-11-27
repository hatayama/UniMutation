using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SampleRunTests
    {
        /// <summary>
        /// A whole run on the sample puts the sample's files back unchanged, writes every report, gives each mutant the
        /// outcome in the sample's expected-outcomes.tsv, and records the run for the Editor window.
        /// </summary>
        [TestMethod]
        public void Run_RestoresTheSampleAndMatchesTheExpectedOutcomes()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-run");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            // An earlier run's record would pass the check on its own.
            File.Delete(LastRunPath(project));
            SampleBackup backup = SampleBackup.Take(project, unity);
            List<string> failures = new List<string>();
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(30));
                if (result.Code != 0)
                {
                    failures.Add("the run exited " + result.Code + ":\n" + result.Output);
                }

                if (SampleFiles.Checksums(project) != backup.Before)
                {
                    failures.Add("the sample's sources were not restored");
                }

                string mutantSwitch = SampleFiles.MutantSwitch(project);
                if (File.Exists(mutantSwitch) || File.Exists(mutantSwitch + ".meta"))
                {
                    failures.Add("the mutant switch is still in the sample");
                }

                foreach (string report in new[] { "mutation-report.json", "mutation-report.html", "summary.md", "outcomes.tsv" })
                {
                    if (!File.Exists(Path.Combine(output, report)))
                    {
                        failures.Add(Path.Combine(output, report) + " was not written");
                    }
                }

                CheckOutcomes(project, output, failures);
                CheckUndetectingTests(output, failures);
                CheckLastRun(project, output, failures);
            }
            finally
            {
                backup.RestoreBackup();
            }

            if (failures.Count > 0)
            {
                Assert.Fail(string.Join("\n", failures) + "\nThe Editor logs are " + Path.Combine(output, "unity-attempt*.log"));
            }
        }

        // The columns of outcomes.tsv that expected-outcomes.tsv holds: where the mutant is, what it changes, and how it
        // ended. The id and the original text are left out, so the sample's comments can change without breaking this.
        private static void CheckOutcomes(string project, string output, List<string> failures)
        {
            string outcomes = Path.Combine(output, "outcomes.tsv");
            if (!File.Exists(outcomes))
            {
                return;
            }

            int[] columns = { 1, 2, 3, 4, 6, 7, 8 };
            List<string> actual = File.ReadAllLines(outcomes).Skip(1)
                .Where(line => line.Length > 0)
                .Select(line => line.Split('\t'))
                .Select(fields => string.Join("\t", columns.Select(column => column < fields.Length ? fields[column] : "")))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
            List<string> expected = File.ReadAllLines(Path.Combine(SampleFiles.Sample(project), "expected-outcomes.tsv")).Skip(1)
                .Where(line => line.Length > 0)
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
            if (!actual.SequenceEqual(expected, StringComparer.Ordinal))
            {
                failures.Add("the outcomes differ from expected-outcomes.tsv\nexpected:\n" + string.Join("\n", expected)
                    + "\nactual:\n" + string.Join("\n", actual));
            }
        }

        private static void CheckUndetectingTests(string output, List<string> failures)
        {
            string summary = Path.Combine(output, "summary.md");
            if (!File.Exists(summary))
            {
                return;
            }

            List<string> section = File.ReadAllLines(summary)
                .SkipWhile(line => !line.StartsWith("## Tests that detected no mutant", StringComparison.Ordinal))
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
                .ToList();
            foreach (string test in new[] { "ConstLimit_IsFifteen", "Classify_Sixteen" })
            {
                if (!section.Any(line => line.Contains(test, StringComparison.Ordinal)))
                {
                    failures.Add("summary.md does not list " + test + " under the tests that detected no mutant");
                }
            }
        }

        private static string LastRunPath(string project)
        {
            return Path.Combine(project, "Library", "UniMutation", "last-run.json");
        }

        private static void CheckLastRun(string project, string output, List<string> failures)
        {
            string path = LastRunPath(project);
            if (!File.Exists(path))
            {
                failures.Add(path + " was not written");
                return;
            }

            using JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(path));
            int exitCode = lastRun.RootElement.GetProperty("exitCode").GetInt32();
            string? outputDirectory = lastRun.RootElement.GetProperty("outputDirectory").GetString();
            if (exitCode != 0 || outputDirectory != output)
            {
                failures.Add("last-run.json has exit code " + exitCode + " and output " + outputDirectory + ", expected 0 and " + output);
            }
        }
    }
}
