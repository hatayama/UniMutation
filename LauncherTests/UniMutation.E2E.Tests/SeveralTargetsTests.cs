using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SeveralTargetsTests
    {
        private const string FirstFile = "Assets/UniMutationSample/Target/SampleMath.cs";
        private const string SecondFile = "Assets/UniMutationSample/ExtendedTarget/SampleText.cs";

        private static readonly string[] Mutators = { "Arithmetic", "Equality", "Logical", "Boolean" };

        /// <summary>
        /// One run on two targets, of which one sees the internals of the other, gives the mutants of each the same outcomes as
        /// a run of its own, and puts both back.
        /// </summary>
        [TestMethod]
        public void Run_TwoTargets_GivesEachItsOutcomes()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-several-targets");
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
                    "--target", "UniMutation.Sample.Target,UniMutation.Sample.ExtendedTarget",
                    "--tests", "UniMutation.Sample.Tests,UniMutation.Sample.ExtendedTests", "--output", output,
                    "--mutators", string.Join(",", Mutators), "--test-filter", @"\.Sample(Math|Text)Tests\.",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                List<string> actual = OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"));
                CollectionAssert.AreEqual(In(FirstFile, OutcomeRows.Expected(project, "expected-outcomes.tsv")), In(FirstFile, actual));
                List<string> second = In(SecondFile, OutcomeRows.Expected(project, "expected-outcomes-extended.tsv"));
                Assert.AreNotEqual(0, second.Count, "the second target has no mutants");
                CollectionAssert.AreEqual(second, In(SecondFile, actual));
                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(output, "summary.md")),
                    "- Target assemblies: `UniMutation.Sample.Target`, `UniMutation.Sample.ExtendedTarget`");
                Assert.IsFalse(SampleFiles.HasMutantSwitch(project), "a mutant switch is left");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        private static List<string> In(string file, IEnumerable<string> rows)
        {
            return rows
                .Where(row => row.StartsWith(file + "\t", StringComparison.Ordinal) && Mutators.Contains(row.Split('\t')[3]))
                .ToList();
        }
    }
}
