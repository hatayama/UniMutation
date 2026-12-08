using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SlowTestTests
    {
        private const string SlowVariable = "UNIMUTATION_SAMPLE_SLOW";
        private const string TestedFile = "Assets/UniMutationSample/Target/SampleMath.cs";

        /// <summary>
        /// A test that takes longer than --guard-seconds without mutants does not make the mutants it passes time out: they end
        /// as when it is fast. Otherwise the mutants it does not detect would count as detected.
        /// </summary>
        [TestMethod]
        public void Run_TestSlowerThanTheGuard_IsNotATimeout()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-slow-test");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(SlowVariable, "1");
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Equality", "--test-filter", @"\.SampleMathTests\.IsAdult",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                List<string> expected = OfIsAdult(OutcomeRows.Expected(project, "expected-outcomes.tsv"));
                Assert.AreEqual(2, expected.Count, "the mutants of IsAdult moved");
                CollectionAssert.AreEqual(expected, OfIsAdult(OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"))));
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(SlowVariable, null);
                backup.RestoreBackup();
            }
        }

        private static List<string> OfIsAdult(IEnumerable<string> rows)
        {
            return rows
                .Where(row => row.StartsWith(TestedFile + "\t", StringComparison.Ordinal) && row.Contains("\tage ", StringComparison.Ordinal))
                .ToList();
        }
    }
}
