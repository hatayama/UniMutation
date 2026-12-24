using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class FailingTestTests
    {
        private const string FailVariable = "UNIMUTATION_SAMPLE_FAIL";
        private const string Failing = "UniMutationSample.Tests.SampleMathTests.Add_FailsOnRequest";

        /// <summary>
        /// A test that fails without mutants does not stop the run: it is left out and named in the summary, and every mutant
        /// ends as in a run without that test. Some of the sample's mutants freeze the Editor, so this holds in every launch.
        /// </summary>
        [TestMethod]
        public void Run_LeavesOutATestThatFailsWithoutMutants()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-failing-test");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(FailVariable, "1");
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Arithmetic,Equality,Logical,Boolean",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                CollectionAssert.AreEqual(
                    new List<string> { "- `" + Failing + "`" },
                    SummarySection.Read(Path.Combine(output, "summary.md"), "## Tests left out because they fail without mutants"));
                CollectionAssert.AreEqual(
                    OutcomeRows.Expected(project, "expected-outcomes.tsv"), OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
                using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "session", "report-input.json")));
                List<string> detectors = report.RootElement.GetProperty("results").EnumerateArray()
                    .SelectMany(mutant => mutant.GetProperty("failedTests").EnumerateArray())
                    .Select(test => test.GetString()!)
                    .ToList();
                CollectionAssert.DoesNotContain(detectors, Failing);
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(FailVariable, null);
                backup.RestoreBackup();
            }
        }
    }
}
