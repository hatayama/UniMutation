using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// Runs in which the whole Editor stands still for a while, as when the computer sleeps. The clocks go on meanwhile, as they do in a
    /// sleep on Windows, so what is running then seems to take far too long.
    /// </summary>
    [TestClass]
    public sealed class StandstillTests
    {
        private const string SlowVariable = "UNIMUTATION_SAMPLE_SLOW";

        // The state's currentId while the runner tests the code without mutants. Those below it stand for no test or for several mutants.
        private const int WithoutMutants = -1;
        private const int Round = -3;

        // The one with mutants is far longer: if the time of the other one counted for the test, it could take that long with a mutant too.
        // Both are below the time after which the watchdog takes the Editor for a frozen one.
        private static readonly TimeSpan PauseWithoutMutants = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan PauseWithMutants = TimeSpan.FromSeconds(14);

        /// <summary>
        /// The tests without mutants and those of each mutant are paused once each. They run again, and every mutant ends as in a run
        /// without a pause. Otherwise the mutants would count as detected, because their test seems to hang.
        /// </summary>
        [TestMethod]
        public void Run_EditorStandsStill_RunsTheSameAgain()
        {
            string output = RunWithPauses("e2e-standstill", Array.Empty<string>(), 3);

            CollectionAssert.AreEqual(
                OutcomeRows.OfIsAdult(OutcomeRows.Expected(E2EEnvironment.Project(), "expected-outcomes.tsv")),
                OutcomeRows.OfIsAdult(OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"))));
        }

        /// <summary>
        /// A search for useless tests runs a round again in which the Editor has stood still, and no test of it seems to hang.
        /// </summary>
        [TestMethod]
        public void FindUselessTests_EditorStandsStill_RunsTheRoundAgain()
        {
            string output = RunWithPauses("e2e-standstill-search", new[] { "--find-useless-tests" }, 2);

            List<string> rows = OutcomeRows.OfIsAdult(OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
            StringAssert.Contains(rows[0], "\tKilled", "the check of the test notices this one:\n" + string.Join("\n", rows));
        }

        // Pauses the Editor once in each run of the test framework, but only in the first of several rounds, and returns the output folder.
        private static string RunWithPauses(string folder, IReadOnlyList<string> extraArguments, int expectedPauses)
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", folder);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(SlowVariable, "2000");
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Equality", "--test-filter", @"\.SampleMathTests\.IsAdult",
                    "--guard-seconds", "1", "--run-seconds", "20", "--log-limit", "1000", "--stale-seconds", "30",
                };
                args.AddRange(extraArguments);
                args.AddRange(E2EEnvironment.ExtraArguments());
                using EntryProcess run = Entry.Start(args);
                HashSet<int> paused = PauseEachRun(run, project, output);

                Assert.AreEqual(0, run.ExitCode, "the run exited " + run.ExitCode + ":\n" + run.Output());
                Assert.AreEqual(expectedPauses, paused.Count, "the runs that were paused: " + string.Join(", ", paused));
                // The first Editor only prepares the project.
                Assert.AreEqual(2, RunInProgress.EditorPids(output).Count, "the Editors that were launched:\n" + run.Output());
                Assert.IsTrue(CountOf("baseline started", output) > 1, "the tests without mutants did not run again");
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(SlowVariable, null);
                backup.RestoreBackup();
            }

            return output;
        }

        private static int CountOf(string message, string output)
        {
            string log = File.ReadAllText(Path.Combine(output, "unity-attempt2.log"));
            return log.Split("[UniMutation] " + message).Length - 1;
        }

        // The ids that the state had in the pauses.
        private static HashSet<int> PauseEachRun(EntryProcess run, string project, string output)
        {
            HashSet<int> paused = new HashSet<int>();
            DateTime deadline = DateTime.UtcNow.AddMinutes(15);
            while (!run.WaitForExit(TimeSpan.FromMilliseconds(50)))
            {
                if (DateTime.UtcNow > deadline)
                {
                    run.Kill();
                    Assert.Fail("the run did not finish:\n" + run.Output());
                }

                int id = RunInProgress.ReadState(project, "currentId");
                bool hasTests = id >= WithoutMutants || id == Round;
                if (hasTests && RunInProgress.IsTestRunning(project) && paused.Add(id))
                {
                    PauseEditor(RunInProgress.LastEditorPid(output), id == WithoutMutants ? PauseWithoutMutants : PauseWithMutants);
                }
            }

            return paused;
        }

        private static void PauseEditor(int processId, TimeSpan pause)
        {
            if (OperatingSystem.IsWindows())
            {
                using Process editor = Process.GetProcessById(processId);
                Assert.AreEqual(0, NtSuspendProcess(editor.Handle), "the Editor was not paused");
                Thread.Sleep(pause);
                Assert.AreEqual(0, NtResumeProcess(editor.Handle), "the Editor does not go on");
                return;
            }

            Signal("-STOP", processId);
            Thread.Sleep(pause);
            Signal("-CONT", processId);
        }

        private static void Signal(string signal, int processId)
        {
            using Process kill = Process.Start("kill", signal + " " + processId);
            kill.WaitForExit();
            Assert.AreEqual(0, kill.ExitCode, "kill " + signal + " failed");
        }

        [DllImport("ntdll.dll")]
        private static extern int NtSuspendProcess(IntPtr process);

        [DllImport("ntdll.dll")]
        private static extern int NtResumeProcess(IntPtr process);
    }
}
