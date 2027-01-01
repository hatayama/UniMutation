using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SampleRunTests
    {
        /// <summary>
        /// A whole run on the sample with the first four mutator types puts the sample's files back unchanged, writes
        /// every report, gives each mutant the outcome in the sample's expected-outcomes.tsv, runs each with only the tests
        /// that can detect it, names the tests that detected no mutant, and records the run for the Editor window.
        /// </summary>
        [TestMethod]
        public void Run_RestoresTheSampleAndMatchesTheExpectedOutcomes()
        {
            // The four types are named because the default list has more; the extended sample covers the others.
            WholeRun run = WholeRun.Run(
                "e2e-run", "UniMutation.Sample.Target", "UniMutation.Sample.Tests", "Arithmetic,Equality,Logical,Boolean",
                "expected-outcomes.tsv");

            CheckTestCounts(run.Output, run.Failures);
            CheckUndetectingTests(run.Output, run.Failures);
            run.FailIfAny();
        }

        // The outcomes alone would be the same if every mutant ran with all the tests.
        private static void CheckTestCounts(string output, List<string> failures)
        {
            string path = Path.Combine(output, "session", "report-input.json");
            if (!File.Exists(path))
            {
                failures.Add(path + " was not written");
                return;
            }

            using JsonDocument report = JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<int, int> totals = report.RootElement.GetProperty("results").EnumerateArray()
                .ToDictionary(result => result.GetProperty("id").GetInt32(), result => result.GetProperty("total").GetInt32());
            Dictionary<string, int> expected = new Dictionary<string, int>
            {
                ["a - b"] = 8,
                ["a - 1"] = 0,
                ["a / 2"] = 6,
                ["a / 3"] = 4,
                ["a / 4"] = 1,
                ["a / 5"] = 0,
            };
            foreach (JsonElement mutant in report.RootElement.GetProperty("mutants").EnumerateArray())
            {
                string replacement = mutant.GetProperty("replacement").GetString()!;
                int id = mutant.GetProperty("id").GetInt32();
                if (expected.Remove(replacement, out int count) && totals[id] != count)
                {
                    failures.Add("the mutant " + replacement + " ran with " + totals[id] + " tests, expected " + count);
                }
            }

            failures.AddRange(expected.Keys.Select(replacement => "there is no mutant " + replacement));
            // The run with one of them shows that the test does not come to the others again either.
            int ranForOnce = report.RootElement.GetProperty("mutants").EnumerateArray()
                .Where(mutant => mutant.GetProperty("relativePath").GetString()!.EndsWith("/SampleTable.cs", StringComparison.Ordinal))
                .Count(mutant => totals[mutant.GetProperty("id").GetInt32()] > 0);
            if (ranForOnce != 1)
            {
                failures.Add(ranForOnce + " mutants of the code that runs only once ran, expected 1");
            }
        }

        private static void CheckUndetectingTests(string output, List<string> failures)
        {
            string summary = Path.Combine(output, "summary.md");
            if (!File.Exists(summary))
            {
                return;
            }

            List<string> undetecting = SummarySection.Read(summary, "## Tests that detected no mutant");
            string[] expected =
            {
                "- `UniMutationSample.Tests.SampleMathTests.Add_ChecksNothing`: passed with 1 of the 1 mutants it reaches",
                "- `UniMutationSample.Tests.SampleMathTests.Add_ReturnsSumOf(0,0,0)`: passed with 1 of the 1 mutants it reaches; other cases of the test detected mutants",
                "- `UniMutationSample.Tests.SampleMathTests.Add_ChecksAnAsset`: passed with 1 of the 1 mutants it reaches; it loads an asset, which may be what it checks",
            };
            if (!undetecting.SequenceEqual(expected))
            {
                failures.Add("summary.md lists other tests that detected no mutant:\n" + string.Join("\n", undetecting));
            }

            List<string> untried = SummarySection.Read(summary, "## Tests that did not run with any mutant they reach");
            // A setup stops two of them, and the code that the third one runs has run before.
            string[] expectedUntried =
            {
                "- `UniMutationSample.Tests.SampleSetupTests.Setup_ChecksNothing`",
                "- `UniMutationSample.Tests.SampleTableTests.GetHeight_IsSeven`",
                "- `UniMutationSample.Tests.Shared.SampleSharedSetupTests.SharedSetup_ChecksNothing`",
            };
            if (!untried.SequenceEqual(expectedUntried))
            {
                failures.Add("summary.md lists other tests that did not run with any mutant:\n" + string.Join("\n", untried));
            }

            List<string> idle = SummarySection.Read(summary, "## Tests that run no mutated code");
            foreach (string test in new[] { "ConstLimit_IsFifteen", "Classify_Sixteen" })
            {
                if (!idle.Any(line => line.Contains(test, StringComparison.Ordinal)))
                {
                    failures.Add("summary.md does not list " + test + " under the tests that run no mutated code");
                }
            }
        }
    }
}
