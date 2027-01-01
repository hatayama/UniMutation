using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class FindUselessTestsTests
    {
        private const string UpdateVariable = "UNIMUTATION_SAMPLE_UPDATE";

        /// <summary>
        /// A run with --find-useless-tests names the sample's useless tests and no other, with fewer mutants than a whole
        /// run. One is stopped by its setup with every mutant it reaches, so nothing is known about it. The summary tells
        /// when only one case of a test is useless, and when a test may check an asset or another assembly that uses the target. The tests
        /// that fail only because the code throws, logs an error or hangs are in a list of their own. Code that the Editor runs again and
        /// again, from a handler of its update or tick or from elsewhere, counts for no test that waits meanwhile, also after the handler
        /// was added again during the tests. Code that a handler runs for a test counts for that test.
        /// A mutant that breaks the Editor for the tests after it proves nothing, and the search goes on in a new Editor, so its
        /// test is listed as one that ran with none. So is a test of code that has run before and does not run again. One of the
        /// sample's mutants freezes the Editor, so the search also goes on across launches. A test that a mutant leaves waiting on the
        /// main thread freezes nothing, and is useful when its check fails for that.
        /// </summary>
        [TestMethod]
        public void Run_NamesOnlyTheUselessTests()
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-find-useless-tests");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(UpdateVariable, "1");
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests,UniMutation.Sample.ExtendedTests",
                    "--output", output,
                    "--mutators", "Arithmetic,Equality,Logical,Boolean", "--find-useless-tests",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                string summary = Path.Combine(output, "summary.md");
                CollectionAssert.AreEqual(
                    new List<string>
                    {
                        "- `UniMutationSample.Tests.SampleMathTests.Add_ChecksNothing`: passed with 1 of the 1 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleMathTests.Add_ReturnsSumOf(0,0,0)`: passed with 1 of the 1 mutants it reaches; other cases of the test detected mutants",
                        "- `UniMutationSample.ExtendedTests.SampleTextTests.Show_WritesTheValue`: passed with 1 of the 1 mutants it reaches; it may test `UniMutation.Sample.ExtendedTarget`, which it calls more than any target",
                        "- `UniMutationSample.Tests.SampleMathTests.Add_ChecksAnAsset`: passed with 1 of the 1 mutants it reaches; it loads an asset, which may be what it checks",
                    },
                    SummarySection.Read(summary, "## Tests that detected no mutant"));
                CollectionAssert.AreEqual(
                    new List<string>
                    {
                        "- `UniMutationSample.Tests.SampleShelfTests.Hold_ChecksNothing`: failed with 1 of the 1 mutants it reaches (preconditions: 1)",
                    },
                    SummarySection.Read(summary, "## Tests that failed only when a precondition or a whole method was broken"));
                CollectionAssert.AreEqual(
                    new List<string>
                    {
                        "- `UniMutationSample.Tests.SampleLoopsTests.FrameTarget_WaitsFrames`: failed with 1 of the 1 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleLoopsTests.Limit_LoopReachesLimit`: failed with 1 of the 1 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleLoopsTests.Step_LoopReachesTen`: failed with 1 of the 1 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleShelfTests.Report_ChecksNothing`: failed with 2 of the 3 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleShelfTests.Take_ChecksNothing`: failed with 1 of the 1 mutants it reaches",
                        "- `UniMutationSample.Tests.SampleWaitsTests.After_CalledByAHandlerInEveryUpdate_CountsUp`: failed with 1 of the 1 mutants it reaches",
                    },
                    SummarySection.Read(summary, "## Other tests that failed only when the code threw, logged an error or hung"));
                CollectionAssert.AreEqual(
                    new List<string>
                    {
                        "- `UniMutationSample.Tests.SampleSetupTests.Setup_ChecksNothing`",
                        "- `UniMutationSample.Tests.SampleStateTests.Close_IsClosed`",
                        "- `UniMutationSample.Tests.SampleTableTests.GetHeight_IsSeven`",
                    },
                    SummarySection.Read(summary, "## Tests that did not run with any mutant they reach"));
                StringAssert.Contains(
                    string.Join("\n", SummarySection.Read(summary, "## Timeout and runtime errors")),
                    "RuntimeError, tests that failed with it also fail without it afterwards");
                string idle = string.Join("\n", SummarySection.Read(summary, "## Tests that run no mutated code"));
                StringAssert.Contains(idle, "ConstLimit_IsFifteen");
                StringAssert.Contains(idle, "SharedSetup_ChecksNothing", "a setup that the fixtures of a namespace share counts for its tests");
                StringAssert.Contains(idle, "Wait_ChecksNothing", "what the Editor runs by itself counts for a test that waits");
                Assert.IsFalse(idle.Contains("Twice_CalledByAHandler"), "what a handler runs for a test does not count for it:\n" + idle);
                // The first launch only prepares the project.
                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(output, "unity-attempt2.log")), "the Editor reaches 4 mutants without any test");
                using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "session", "report-input.json")));
                CollectionAssert.AreEqual(
                    new[] { "UniMutationSample.Tests.SampleLoopsTests.Limit_LoopReachesLimit" },
                    report.RootElement.GetProperty("results").EnumerateArray()
                        .Where(ended => ended.GetProperty("outcome").GetString() == "TimeoutWatchdog")
                        .Select(ended => ended.GetProperty("lastStartedTest").GetString())
                        .ToArray(),
                    "the tests that froze the Editor");
                int ran = report.RootElement.GetProperty("results").GetArrayLength();
                int planned = report.RootElement.GetProperty("mutants").EnumerateArray()
                    .Count(mutant => mutant.GetProperty("status").GetString() == "Pending");
                // Not fewer, because the tests that check nothing meet all their mutants, and the order depends on how long tests take.
                Assert.IsTrue(ran * 3 < planned * 2, ran + " of " + planned + " mutants ran");
                // It runs for three updates, and the code that the Editor runs all the time in each of them.
                int reached = report.RootElement.GetProperty("tests").EnumerateArray()
                    .Single(test => test.GetProperty("fullName").GetString()!.EndsWith(".FrameTarget_WaitsFrames", StringComparison.Ordinal))
                    .GetProperty("reached").GetInt32();
                Assert.AreEqual(1, reached, "the mutants that a test of several updates reaches");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(UpdateVariable, null);
                backup.RestoreBackup();
            }
        }
    }
}
