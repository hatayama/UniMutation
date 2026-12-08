using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class TestFilterTests
    {
        private const string TestedFile = "Assets/UniMutationSample/Target/SampleMath.cs";

        /// <summary>
        /// A run with --test-filter runs only the matching tests, in every Editor launch: the mutants of the file they test
        /// end as in a whole run, and no test runs the code of the others.
        /// </summary>
        [TestMethod]
        public void Run_OneFixture_RunsOnlyItsTests()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-test-filter");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Arithmetic,Equality,Logical,Boolean", "--test-filter", @"\.Sample(Math|None)Tests\.",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                List<string> tests = TestNames(Path.Combine(output, "mutation-report.json"));
                Assert.AreNotEqual(0, tests.Count, "the report has no tests");
                CollectionAssert.AreEqual(new List<string>(), tests.Where(test => !test.Contains(".SampleMathTests.", StringComparison.Ordinal)).ToList());
                List<string> actual = OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"));
                CollectionAssert.AreEqual(InTestedFile(OutcomeRows.Expected(project, "expected-outcomes.tsv")), InTestedFile(actual));
                List<string> others = actual.Except(InTestedFile(actual)).ToList();
                Assert.AreNotEqual(0, others.Count, "the other file has no mutants");
                CollectionAssert.AreEqual(new List<string>(), others.Where(row => !row.EndsWith("\tPending\tNoCoverage", StringComparison.Ordinal)).ToList());
                StringAssert.Contains(File.ReadAllText(Path.Combine(output, "summary.md")), @"- Only the tests that match: `\.Sample(Math|None)Tests\.`");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        private static List<string> InTestedFile(IEnumerable<string> rows)
        {
            return rows.Where(row => row.StartsWith(TestedFile + "\t", StringComparison.Ordinal)).ToList();
        }

        private static List<string> TestNames(string reportPath)
        {
            using JsonDocument report = JsonDocument.Parse(File.ReadAllText(reportPath));
            return report.RootElement.GetProperty("testFiles").EnumerateObject()
                .SelectMany(file => file.Value.GetProperty("tests").EnumerateArray())
                .Select(test => test.GetProperty("name").GetString()!)
                .ToList();
        }
    }
}
