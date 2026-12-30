using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class ExcludeTests
    {
        private const string MutatedFile = "Assets/UniMutationSample/Target/SampleMath.cs";
        private const string Exclude = @"/Sample(?!Math)\w+\.cs$";

        // The expression of the method IsAdult.
        private const string ExcludeCode = "^age >= 18$";

        /// <summary>
        /// A run with --exclude leaves the matching files of the target alone: they have no mutants. With --exclude-code, those in
        /// the matching code of the other file do not run. The others end as in a whole run.
        /// </summary>
        [TestMethod]
        public void Run_FilesAndCodeExcluded_RunsOnlyTheOtherMutants()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-exclude");
                if (Directory.Exists(output))
                {
                    Directory.Delete(output, true);
                }

                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Arithmetic,Equality,Logical,Boolean", "--exclude", Exclude, "--exclude-code", ExcludeCode,
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                List<string> expected = OutcomeRows.Expected(project, "expected-outcomes.tsv")
                    .Where(row => row.StartsWith(MutatedFile + "\t", StringComparison.Ordinal))
                    .ToList();
                List<string> excluded = OutcomeRows.OfIsAdult(expected);
                CollectionAssert.AreEqual(
                    OutcomeRows.WhenOnly(expected, row => !excluded.Contains(row)), OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(output, "summary.md")),
                    "- Files that match were not mutated: `" + Exclude + "`\n" +
                    "- Code that matches was not mutated: `" + ExcludeCode + "` (" + excluded.Count + " mutants)\n");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }
    }
}
