using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class KillTests
    {
        // The state's currentId while the runner tests the code without mutants.
        private const int WithoutMutants = -1;
        private const string SlowVariable = "UNIMUTATION_SAMPLE_SLOW";

        private static readonly Regex AttemptLine = new Regex(@"attempt \d+: pid (\d+),", RegexOptions.CultureInvariant);

        /// <summary>
        /// A run killed at once in the middle, entry script, launcher and Editor together as a power cut would, leaves the
        /// sample mutated, and restore puts every file back and removes the session.
        /// </summary>
        [TestMethod]
        public void Run_KilledMidway_RestoreBringsTheSampleBack()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-kill");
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
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                using EntryProcess run = Entry.Start(args);
                DateTime deadline = DateTime.UtcNow.AddSeconds(300);
                while (NextIndex(project) < 3 && DateTime.UtcNow < deadline && !run.HasExited)
                {
                    Thread.Sleep(2000);
                }

                if (NextIndex(project) < 3)
                {
                    run.Kill();
                    Assert.Fail("the run did not get past three mutants:\n" + run.Output());
                }

                // Windows offers no public API for a process's children, so the Editor's pid comes from the watchdog's log.
                int editor = LastEditorPid(output);
                run.Kill();
                DateTime killDeadline = DateTime.UtcNow.AddSeconds(30);
                while (IsRunning(editor) && DateTime.UtcNow < killDeadline)
                {
                    Thread.Sleep(1000);
                }

                if (IsRunning(editor))
                {
                    // Restoring while the Editor still runs would race with it.
                    Assert.Fail("the Editor " + editor + " is still alive after the kill");
                }

                Assert.AreNotEqual(backup.Before, SampleFiles.Checksums(project), "the sample was not mutated when the run was killed");

                EntryResult restore = Entry.Run(new[] { "restore", "--unity", unity, "--project", project }, TimeSpan.FromMinutes(5));
                Assert.AreEqual(0, restore.Code, "restore exited " + restore.Code + ":\n" + restore.Output);
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample's sources were not restored");
                Assert.IsFalse(SampleFiles.HasMutantSwitch(project), "the mutant switch is still in the sample");
                Assert.IsFalse(Directory.Exists(SampleFiles.Session(project)), "the session is still there after restore");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        /// <summary>
        /// A run stopped as a whole while it tests the code without mutants goes on with resume, which runs those tests again,
        /// and every mutant ends as in a run that was never stopped. A sample test is made slow, so that the run can be stopped
        /// before those tests are over.
        /// </summary>
        [TestMethod]
        public void Run_KilledWithoutMutants_ResumeRunsTheTestsAgain()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-kill-baseline");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(SlowVariable, "1500");
            try
            {
                List<string> args = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--mutators", "Arithmetic,Equality,Logical,Boolean",
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                using EntryProcess run = Entry.Start(args);
                DateTime deadline = DateTime.UtcNow.AddSeconds(300);
                while (ReadState(project, "currentId") != WithoutMutants && DateTime.UtcNow < deadline && !run.HasExited)
                {
                    Thread.Sleep(100);
                }

                if (ReadState(project, "currentId") != WithoutMutants)
                {
                    run.Kill();
                    Assert.Fail("the run was not seen testing the code without mutants:\n" + run.Output());
                }

                int editor = LastEditorPid(output);
                run.Kill();
                WaitForTheEnd(editor);
                Assert.AreEqual(WithoutMutants, ReadState(project, "currentId"), "the tests without mutants were over when the run was killed");

                List<string> resume = new List<string> { "resume", "--unity", unity, "--project", project, "--stale-seconds", "20" };
                resume.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult resumed = Entry.Run(resume, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, resumed.Code, "resume exited " + resumed.Code + ":\n" + resumed.Output);
                CollectionAssert.AreEqual(
                    OutcomeRows.Expected(project, "expected-outcomes.tsv"), OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv")));
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(SlowVariable, null);
                backup.RestoreBackup();
            }
        }

        /// <summary>
        /// A run that is stopped while a mutant is on goes on with resume, and that mutant ends as in a run that was never stopped. Outside
        /// Windows the kill command stops the launcher, which ends the Editor first. On Windows everything is killed at once. The two
        /// mutants of the slow test are on for more than a second each, so that the run can be stopped before the first one is over.
        /// </summary>
        [TestMethod]
        public void Run_StoppedDuringAMutant_ResumeRunsItAgain()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-stop");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            Environment.SetEnvironmentVariable(SlowVariable, "1500");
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
                using EntryProcess run = Entry.Start(args);
                DateTime deadline = DateTime.UtcNow.AddSeconds(300);
                while (ReadState(project, "currentId") < 0 && DateTime.UtcNow < deadline && !run.HasExited)
                {
                    Thread.Sleep(100);
                }

                if (ReadState(project, "currentId") < 0)
                {
                    run.Kill();
                    Assert.Fail("the run was not seen running a mutant:\n" + run.Output());
                }

                int editor = LastEditorPid(output);
                Stop(run);
                WaitForTheEnd(editor);
                Assert.IsTrue(ReadState(project, "currentId") >= 0, "no mutant was on when the run was stopped");

                List<string> resume = new List<string> { "resume", "--unity", unity, "--project", project, "--stale-seconds", "20" };
                resume.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult resumed = Entry.Run(resume, TimeSpan.FromMinutes(15));

                Assert.AreEqual(0, resumed.Code, "resume exited " + resumed.Code + ":\n" + resumed.Output);
                List<string> expected = OutcomeRows.OfIsAdult(OutcomeRows.Expected(project, "expected-outcomes.tsv"));
                CollectionAssert.AreEqual(expected, OutcomeRows.OfIsAdult(OutcomeRows.Actual(Path.Combine(output, "outcomes.tsv"))));
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample changed");
            }
            finally
            {
                Environment.SetEnvironmentVariable(SlowVariable, null);
                backup.RestoreBackup();
            }
        }

        // Windows has no command that asks one process to stop.
        private static void Stop(EntryProcess run)
        {
            if (OperatingSystem.IsWindows())
            {
                run.Kill();
                return;
            }

            run.AskToStop();
            if (!run.WaitForExit(TimeSpan.FromSeconds(60)))
            {
                run.Kill();
                Assert.Fail("the run did not stop:\n" + run.Output());
            }

            Assert.AreEqual(130, run.ExitCode, "the run exited " + run.ExitCode + ":\n" + run.Output());
        }

        /// <summary>
        /// When only the Editor dies before the run has started, as when Unity crashes, the run starts another one and goes on. It is
        /// killed at its very start: one that is killed while it starts a process can leave a copy of itself that keeps the project locked.
        /// </summary>
        [TestMethod]
        public void Run_EditorDiesAtItsStart_AnotherOneGoesOn()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-kill-editor");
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
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output, "--prepare-only",
                };
                args.AddRange(E2EEnvironment.ExtraArguments());
                using EntryProcess run = Entry.Start(args);
                DateTime deadline = DateTime.UtcNow.AddSeconds(300);
                while (EditorPids(output).Count == 0 && DateTime.UtcNow < deadline && !run.HasExited)
                {
                    Thread.Sleep(100);
                }

                if (EditorPids(output).Count == 0)
                {
                    run.Kill();
                    Assert.Fail("the run did not launch an Editor:\n" + run.Output());
                }

                KillAlone(EditorPids(output)[0]);
                if (!run.WaitForExit(TimeSpan.FromMinutes(10)))
                {
                    run.Kill();
                    Assert.Fail("the run did not finish after its first Editor had died:\n" + run.Output());
                }

                Assert.AreEqual(0, run.ExitCode, "the run exited " + run.ExitCode + ":\n" + run.Output());
                // It can be launched more than once more, because a killed Editor may take a moment to let go of the project.
                Assert.AreNotEqual(1, EditorPids(output).Count, "no other Editor was launched");
                Assert.IsTrue(SampleFiles.HasMutantSwitch(project), "the sample was not prepared");

                EntryResult restore = Entry.Run(new[] { "restore", "--unity", unity, "--project", project }, TimeSpan.FromMinutes(5));
                Assert.AreEqual(0, restore.Code, "restore exited " + restore.Code + ":\n" + restore.Output);
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample's sources were not restored");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        // -1 until the runner has written its state, which it rewrites after every mutant.
        private static int NextIndex(string project)
        {
            return ReadState(project, "nextIndex");
        }

        // A number of the runner's state, or int.MinValue while there is none to read.
        private static int ReadState(string project, string name)
        {
            string state = Path.Combine(SampleFiles.Session(project), "state.json");
            try
            {
                using FileStream stream = new FileStream(state, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using JsonDocument document = JsonDocument.Parse(stream);
                return document.RootElement.GetProperty(name).GetInt32();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is JsonException || exception is KeyNotFoundException)
            {
                return name == "nextIndex" ? -1 : int.MinValue;
            }
        }

        private static void WaitForTheEnd(int editor)
        {
            DateTime killDeadline = DateTime.UtcNow.AddSeconds(30);
            while (IsRunning(editor) && DateTime.UtcNow < killDeadline)
            {
                Thread.Sleep(1000);
            }

            // Resuming or restoring while the Editor still runs would race with it.
            Assert.IsFalse(IsRunning(editor), "the Editor " + editor + " is still alive after the kill");
        }

        private static int LastEditorPid(string output)
        {
            List<int> editors = EditorPids(output);
            Assert.AreNotEqual(0, editors.Count, "no Editor launch in the watchdog's log in " + output);
            return editors[editors.Count - 1];
        }

        // The Editors that the watchdog has launched, in order.
        private static List<int> EditorPids(string output)
        {
            string log = Path.Combine(output, "watchdog.log");
            if (!File.Exists(log))
            {
                return new List<int>();
            }

            // The watchdog appends to its log while this reads it; on Windows a plain read would lock it out.
            using FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream);
            return AttemptLine.Matches(reader.ReadToEnd()).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        }

        // Without the processes it started, as when it crashes.
        private static void KillAlone(int processId)
        {
            using Process process = Process.GetProcessById(processId);
            process.Kill();
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}
