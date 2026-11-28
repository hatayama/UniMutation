using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SampleRunTests
    {
        /// <summary>
        /// A whole run on the sample with the first four mutator types puts the sample's files back unchanged, writes
        /// every report, gives each mutant the outcome in the sample's expected-outcomes.tsv, names the tests that
        /// detected no mutant, and records the run for the Editor window.
        /// </summary>
        [TestMethod]
        public void Run_RestoresTheSampleAndMatchesTheExpectedOutcomes()
        {
            // The four types are named because the default list has more; the extended sample covers the others.
            WholeRun run = WholeRun.Run(
                "e2e-run", "UniMutation.Sample.Target", "UniMutation.Sample.Tests", "Arithmetic,Equality,Logical,Boolean",
                "expected-outcomes.tsv");

            CheckUndetectingTests(run.Output, run.Failures);
            run.FailIfAny();
        }

        private static void CheckUndetectingTests(string output, List<string> failures)
        {
            string summary = Path.Combine(output, "summary.md");
            if (!File.Exists(summary))
            {
                return;
            }

            List<string> section = File.ReadAllLines(summary)
                .SkipWhile(line => !line.StartsWith("## Tests that detected no mutant", StringComparison.Ordinal))
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
                .ToList();
            foreach (string test in new[] { "ConstLimit_IsFifteen", "Classify_Sixteen" })
            {
                if (!section.Any(line => line.Contains(test, StringComparison.Ordinal)))
                {
                    failures.Add("summary.md does not list " + test + " under the tests that detected no mutant");
                }
            }
        }
    }
}
