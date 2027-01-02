using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SinceTests
    {
        private const string ChangedFile = "Assets/UniMutationSample/Target/SampleMath.cs";

        // In an assembly that the run does not name as a target.
        private const string ChangedElsewhere = "Assets/UniMutationSample/ExtendedTarget/SampleText.cs";

        private const string TestsFolder = "Assets/UniMutationSample/Tests/";

        // The line of the only mutants of the method Max.
        private const string MaxComparison = "\t22\t";

        /// <summary>
        /// A run with --since runs only the mutants of the method changed since the revision, which end as in a whole run. The
        /// others of its file are ignored, the other files of the target have none, and the change is still there afterwards. The
        /// summary names the changed code that runs only once, which no run can test, and the changed file that is in no target, but
        /// not the changed tests.
        /// </summary>
        [TestMethod]
        public void Run_OneMethodChanged_RunsOnlyItsMutants()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                using SampleHistory history = new SampleHistory(project);
                string path = Path.Combine(project, ChangedFile);
                string text = File.ReadAllText(path);
                // Changes the method Max and a static field, and moves none of their mutants.
                File.WriteAllText(path, text
                    .Replace("return b;", "return (b);", StringComparison.Ordinal)
                    .Replace("StaticThreshold = 3 * 2;", "StaticThreshold = 3 * 2, Unused = 1;", StringComparison.Ordinal));
                File.AppendAllText(Path.Combine(project, ChangedElsewhere), "// changed\n");
                File.AppendAllText(Path.Combine(project, TestsFolder + "SampleMathTests.cs"), "// changed\n");
                string changed = SampleFiles.Checksums(project);

                string output = Run(project, unity, "e2e-since-changed");

                List<string> expected = OutcomeRows.Expected(project, "expected-outcomes.tsv")
                    .Where(row => row.StartsWith(ChangedFile + "\t", StringComparison.Ordinal))
                    .ToList();
                CollectionAssert.AreEqual(
                    OutcomeRows.WhenOnly(expected, row => row.StartsWith(ChangedFile + MaxComparison, StringComparison.Ordinal)),
                    OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
                string summary = Path.Combine(output, "summary.md");
                StringAssert.Contains(File.ReadAllText(summary), "## Changed files\n\n- `" + ChangedFile + "`\n");
                Assert.AreEqual(
                    "- `" + ChangedFile + "`: 1 mutant(s), line 11", SummarySection.Read(summary, "## Changed code that could not be tested").Last());
                CollectionAssert.AreEqual(
                    new[] { "- `" + ChangedElsewhere + "`" },
                    SummarySection.Read(summary, "## Changed files that are in no target").Where(line => line.StartsWith("- ", StringComparison.Ordinal)).ToList());
                // The change is in the last line of the method, and the mutant that survives in its first.
                StringAssert.EndsWith(SummarySection.Read(summary, "## Survived mutants").Single(), "`a >= b` (unchanged line)");
                Assert.AreEqual(changed, SampleFiles.Checksums(project), "the sample's sources were not put back with the change");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        /// <summary>
        /// A run with --since and nothing changed since the revision ends well after one Editor launch, with the reports of
        /// a run without mutants, and leaves no session behind.
        /// </summary>
        [TestMethod]
        public void Run_NothingChanged_FinishesWithoutMutants()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                using SampleHistory history = new SampleHistory(project);

                string output = Run(project, unity, "e2e-since-nothing");

                Assert.AreEqual(0, OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")).Count);
                StringAssert.Contains(File.ReadAllText(Path.Combine(output, "summary.md")), "## Changed files\n\nNone.\n");
                Assert.IsTrue(File.Exists(Path.Combine(output, "mutation-report.html")), "the HTML report was not written");
                Assert.IsFalse(File.Exists(Path.Combine(output, "unity-attempt2.log")), "the Editor was launched again");
                Assert.IsFalse(Directory.Exists(SampleFiles.Session(project)), "the session should have moved into the output folder");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        private static string Run(string project, string unity, string outputName)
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
                "--mutators", "Arithmetic,Equality,Logical,Boolean", "--since", "HEAD",
                "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
            };
            args.AddRange(E2EEnvironment.ExtraArguments());
            EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));
            Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
            return output;
        }
    }
}
