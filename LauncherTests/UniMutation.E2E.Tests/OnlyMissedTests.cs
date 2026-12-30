using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class OnlyMissedTests
    {
        private const string MutatedFile = "Assets/UniMutationSample/Target/SampleMath.cs";
        private const string Exclude = @"/Sample(?!Math)\w+\.cs$";

        /// <summary>
        /// A run with --only-missed on the report of an earlier run runs only the mutants that survived there, which end the same
        /// way as the tests are still the same, and lists the others of the file without running them.
        /// </summary>
        [TestMethod]
        public void Run_AfterARunWithSurvivors_RunsOnlyThose()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                string earlier = Run(project, unity, "e2e-missed-earlier", "--exclude", Exclude);

                string output = Run(project, unity, "e2e-missed", "--only-missed", earlier);

                List<string> expected = OutcomeRows.Expected(project, "expected-outcomes.tsv")
                    .Where(row => row.StartsWith(MutatedFile + "\t", StringComparison.Ordinal))
                    .ToList();
                CollectionAssert.AreEqual(expected, OutcomeRows.Actual(Path.Combine(earlier, "outcomes.tsv")));
                CollectionAssert.AreEqual(
                    expected.Select(IgnoredUnlessMissed).OrderBy(row => row, StringComparer.Ordinal).ToList(),
                    OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
                int missed = expected.Count(IsMissed);
                Assert.IsTrue(missed > 0, "the sample has no mutant that its tests miss");
                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(output, "summary.md")),
                    "- Only the mutants that no test detected in `Library/UniMutation/dev/e2e-missed-earlier`: " +
                    missed + " there, " + missed + " run again, 0 can no longer run, 0 not found\n");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        private static bool IsMissed(string row)
        {
            return row.EndsWith("\tSurvived", StringComparison.Ordinal) || row.EndsWith("\tNoCoverage", StringComparison.Ordinal);
        }

        // The last two columns are whether the mutant can run and how it ended.
        private static string IgnoredUnlessMissed(string row)
        {
            string[] fields = row.Split('\t');
            if (fields[^2] != "Pending" || IsMissed(row))
            {
                return row;
            }

            return string.Join("\t", fields.SkipLast(2).Concat(new[] { "Ignored", "" }));
        }

        private static string Run(string project, string unity, string outputName, string option, string value)
        {
            string output = Path.Combine(project, "Library", "UniMutation", "dev", outputName);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            List<string> args = new List<string>
            {
                "run", "--unity", unity, "--project", project,
                "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                "--mutators", "Arithmetic,Equality,Logical,Boolean", option, value,
                "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
            };
            args.AddRange(E2EEnvironment.ExtraArguments());
            EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));
            Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
            return output;
        }
    }
}
