using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class FailedTestRunTests
    {
        private const string FailVariable = "UNIMUTATION_SAMPLE_PREBUILD";
        private const string TestedFile = "Assets/UniMutationSample/Target/SampleMath.cs";

        /// <summary>
        /// The test framework stops before the first test when something that an earlier mutant left behind throws there. That
        /// says nothing about the mutant, so it runs again in a new Editor and ends as if nothing had happened.
        /// </summary>
        [TestMethod]
        public void Run_FrameworkStopsAfterAnotherMutant_RunsTheMutantAgain()
        {
            CollectionAssert.AreEqual(new List<string> { "Survived", "Killed" }, OutcomesOfIsAdult("e2e-failed-run-leftover", "leftover"));
        }

        /// <summary>
        /// A mutant that stops the test framework before the first test on its own is recorded as a runtime error, and the run
        /// goes on.
        /// </summary>
        [TestMethod]
        public void Run_MutantStopsTheFramework_IsARuntimeError()
        {
            CollectionAssert.AreEqual(new List<string> { "Survived", "RuntimeError" }, OutcomesOfIsAdult("e2e-failed-run-mutant", "mutant"));
        }

        // The outcomes of the mutants "age > 18" and "age < 18", in this order.
        private static List<string> OutcomesOfIsAdult(string folder, string mode)
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", folder);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(FailVariable, mode);
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Equality", "--test-filter", @"\.SamplePrebuildTests\.",
                    "--guard-seconds", "1", "--run-seconds", "5", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
                string[] rows = OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"))
                    .Where(row => row.StartsWith(TestedFile + "\t", StringComparison.Ordinal))
                    .ToArray();
                return new[] { "\tage > 18\t", "\tage < 18\t" }
                    .Select(change => rows.Single(row => row.Contains(change, StringComparison.Ordinal)).Split('\t')[6])
                    .ToList();
            }
            finally
            {
                Environment.SetEnvironmentVariable(FailVariable, null);
                backup.RestoreBackup();
            }
        }
    }
}
