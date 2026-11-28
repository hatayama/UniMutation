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
                string mutantSwitch = SampleFiles.MutantSwitch(project);
                Assert.IsFalse(File.Exists(mutantSwitch) || File.Exists(mutantSwitch + ".meta"), "the mutant switch is still in the sample");
                Assert.IsFalse(Directory.Exists(SampleFiles.Session(project)), "the session is still there after restore");
            }
            finally
            {
                backup.RestoreBackup();
            }
        }

        // -1 until the runner has written its state, which it rewrites after every mutant.
        private static int NextIndex(string project)
        {
            string state = Path.Combine(SampleFiles.Session(project), "state.json");
            try
            {
                using FileStream stream = new FileStream(state, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using JsonDocument document = JsonDocument.Parse(stream);
                return document.RootElement.GetProperty("nextIndex").GetInt32();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is JsonException || exception is KeyNotFoundException)
            {
                return -1;
            }
        }

        private static int LastEditorPid(string output)
        {
            string log = Path.Combine(output, "watchdog.log");
            // The watchdog appends to its log while this reads it; on Windows a plain read would lock it out.
            using FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream);
            Match? last = reader.ReadToEnd().Split('\n').Select(line => AttemptLine.Match(line)).LastOrDefault(match => match.Success);
            if (last == null)
            {
                Assert.Fail("no Editor launch in " + log);
            }

            return int.Parse(last!.Groups[1].Value, CultureInfo.InvariantCulture);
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
