using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class SlowTestTests
    {
        private const string SlowTest = "UNIMUTATION_SAMPLE_SLOW";
        private const string SlowSetup = "UNIMUTATION_SAMPLE_SLOW_SETUP";

        /// <summary>
        /// A test that keeps the Editor busy for longer than --stale-seconds without mutants does not end the run before the mutants.
        /// Neither that limit nor the one of --guard-seconds makes the mutants it passes time out: they end as when it is fast.
        /// Otherwise the mutants it does not detect would count as detected.
        /// </summary>
        [TestMethod]
        public void Run_TestSlowerThanTheGuardAndTheWatchdog_IsNotATimeout()
        {
            // Well above the limit, because the watchdog looks only every 2 seconds.
            RunIsAdult("e2e-slow-test", "14000", "10", "10");
        }

        /// <summary>
        /// A test that takes longer than --run-seconds without mutants does not stop the run before the mutants, and does not
        /// make the mutants it passes time out either: they end as when it is fast.
        /// </summary>
        [TestMethod]
        public void Run_TestSlowerThanTheRunDeadline_IsNotATimeout()
        {
            RunIsAdult("e2e-slow-run", "1500", "1", "20");
        }

        /// <summary>
        /// The one-time setup of a fixture does not count for its tests. When it takes longer than --run-seconds, the mutants of the
        /// fixture end as when it is fast.
        /// </summary>
        [TestMethod]
        public void Run_SetupSlowerThanTheRunDeadline_IsNotATimeout()
        {
            // The time outside the tests is shared by all of them, so with only a few tests the setup would hardly show.
            Run("e2e-slow-setup", SlowSetup, "5000", "Boolean", @"\.Sample(Setup|Math)Tests\.", "1", "20", OutcomeRows.OfSetups);
        }

        private static void RunIsAdult(string folder, string milliseconds, string runSeconds, string staleSeconds)
        {
            Run(folder, SlowTest, milliseconds, "Equality", @"\.SampleMathTests\.IsAdult", runSeconds, staleSeconds, OutcomeRows.OfIsAdult);
        }

        // The guard has 1 second.
        private static void Run(
            string folder,
            string variable,
            string milliseconds,
            string mutators,
            string testFilter,
            string runSeconds,
            string staleSeconds,
            Func<IEnumerable<string>, List<string>> comparedRows)
        {
            string project = E2EEnvironment.Project();
            string unity = E2EEnvironment.Unity();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", folder);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(variable, milliseconds);
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", mutators, "--test-filter", testFilter,
                    "--guard-seconds", "1", "--run-seconds", runSeconds, "--log-limit", "1000", "--stale-seconds", staleSeconds,
                };
                args.AddRange(E2EEnvironment.ExtraArguments());

                EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, result.Code, "the run exited " + result.Code + ":\n" + result.Output);
                List<string> expected = comparedRows(OutcomeRows.Expected(project, "expected-outcomes.tsv"));
                Assert.AreEqual(2, expected.Count, "the mutants moved");
                CollectionAssert.AreEqual(expected, comparedRows(OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"))));
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, null);
                backup.RestoreBackup();
            }
        }
    }
}
