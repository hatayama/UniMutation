using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// A whole run of one of the sample's targets through the entry script, and the checks every whole run must pass.
    /// </summary>
    internal sealed class WholeRun
    {
        private readonly string project;

        private WholeRun(string project, string output, List<string> failures)
        {
            this.project = project;
            Output = output;
            Failures = failures;
        }

        /// <summary>The run's output folder.</summary>
        public string Output { get; }

        /// <summary>What differs from a good run so far; a test adds its own findings before calling FailIfAny.</summary>
        public List<string> Failures { get; }

        /// <summary>
        /// Runs <paramref name="target"/> against <paramref name="tests"/> with the given mutator types into
        /// Library/UniMutation/dev/<paramref name="outputName"/>, then puts the sample back whatever happened. A good run
        /// exits 0, leaves the sample's files as they were, writes every report, gives each mutant the outcome in the
        /// sample's <paramref name="expectedTable"/>, and records itself in last-run.json.
        /// </summary>
        public static WholeRun Run(string outputName, string target, string tests, string mutators, string expectedTable)
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", outputName);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            // An earlier run's record would pass the check on its own.
            File.Delete(LastRunPath(project));
            SampleBackup backup = SampleBackup.Take(project, unity);
            WholeRun run = new WholeRun(project, output, new List<string>());
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", target, "--tests", tests, "--output", output, "--mutators", mutators,
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(30));
                if (result.Code != 0)
                {
                    run.Failures.Add("the run exited " + result.Code + ":\n" + result.Output);
                }

                if (SampleFiles.Checksums(project) != backup.Before)
                {
                    run.Failures.Add("the sample's sources were not restored");
                }

                string mutantSwitch = SampleFiles.MutantSwitch(project);
                if (File.Exists(mutantSwitch) || File.Exists(mutantSwitch + ".meta"))
                {
                    run.Failures.Add("the mutant switch is still in the sample");
                }

                foreach (string report in new[] { "mutation-report.json", "mutation-report.html", "summary.md", "outcomes.tsv" })
                {
                    if (!File.Exists(Path.Combine(output, report)))
                    {
                        run.Failures.Add(Path.Combine(output, report) + " was not written");
                    }
                }

                run.CheckOutcomes(expectedTable);
                run.CheckLastRun();
            }
            finally
            {
                backup.RestoreBackup();
            }

            return run;
        }

        /// <summary>
        /// Fails the test with every finding, pointing at the Editor logs.
        /// </summary>
        public void FailIfAny()
        {
            if (Failures.Count > 0)
            {
                Assert.Fail(string.Join("\n", Failures) + "\nThe Editor logs are " + Path.Combine(Output, "unity-attempt*.log"));
            }
        }

        private static string LastRunPath(string project)
        {
            return Path.Combine(project, "Library", "UniMutation", "last-run.json");
        }

        // The columns of outcomes.tsv that the expected table holds: where the mutant is, what it changes, and how it
        // ended. The id and the original text are left out, so the sample's comments can change without breaking this.
        private void CheckOutcomes(string expectedTable)
        {
            string outcomes = Path.Combine(Output, "outcomes.tsv");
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
            List<string> expected = File.ReadAllLines(Path.Combine(SampleFiles.Sample(project), expectedTable)).Skip(1)
                .Where(line => line.Length > 0)
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
            if (!actual.SequenceEqual(expected, StringComparer.Ordinal))
            {
                Failures.Add("the outcomes differ from " + expectedTable + "\nexpected:\n" + string.Join("\n", expected)
                    + "\nactual:\n" + string.Join("\n", actual));
            }
        }

        private void CheckLastRun()
        {
            string path = LastRunPath(project);
            if (!File.Exists(path))
            {
                Failures.Add(path + " was not written");
                return;
            }

            using JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(path));
            int exitCode = lastRun.RootElement.GetProperty("exitCode").GetInt32();
            string? outputDirectory = lastRun.RootElement.GetProperty("outputDirectory").GetString();
            if (exitCode != 0 || outputDirectory != Output)
            {
                Failures.Add("last-run.json has exit code " + exitCode + " and output " + outputDirectory + ", expected 0 and " + Output);
            }
        }
    }
}
