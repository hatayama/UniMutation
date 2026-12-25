using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// The ways an Editor can end under the watchdog, with the fake Unity in place of Unity and of the worker. Every case
    /// runs on a fresh fake project with a manifest in its session, as if the target were mutated; only the cases named
    /// "not-prepared" have none.
    /// </summary>
    public abstract class WatchdogCaseTestsBase
    {
        private const int GraceSeconds = 5;

        // A .NET process uses some tens of MB doing nothing; the memory cases hold 512 MB.
        private const int MemoryLimitMb = 256;

        private const string Killed = "{killed}";

        /// <summary>
        /// The exit code the watchdog records for an Editor it killed.
        /// </summary>
        protected abstract int KilledCode { get; }

        internal abstract IWatchdogUnderTest CreateWatchdog();

        /// <summary>
        /// Each way an Editor can end leads to the watchdog's expected exit code, last-exit record, number of launches
        /// and number of restores; a killed Editor's child process is stopped with it.
        /// </summary>
        [TestMethod]
        // The Editor restores the files itself before it writes done, so the watchdog restores only when it gives up.
        [DataRow("done-marker", "done-marker", 3, false, 0, "", 1, 0, DisplayName = "done-marker")]
        // The preparing launch exits with 5 and the watchdog launches the runner.
        [DataRow("prepared-relaunch", "prepared", 3, false, 0, "", 2, 0, DisplayName = "prepared-relaunch")]
        [DataRow("prepare-only", "prepared", 3, true, 0, "", 1, 0, DisplayName = "prepare-only")]
        [DataRow("runner-error", "runner-error", 3, false, 4, "", 1, 1, DisplayName = "runner-error")]
        // A heartbeat that goes stale gets the Editor killed with its child and relaunched once.
        [DataRow("stale-heartbeat", "stale", 3, false, 0, "code=" + Killed + " reason=stale", 2, 0, DisplayName = "stale-heartbeat")]
        // A test that takes long without mutants takes as long with one, and killing it would count the mutant as detected.
        [DataRow("slow-test", "slow-test", 3, false, 0, "", 1, 0, DisplayName = "slow-test")]
        [DataRow("stale-slow-test", "stale-slow-test", 3, false, 0, "code=" + Killed + " reason=stale", 2, 0, DisplayName = "stale-slow-test")]
        // The case writes its heartbeat once, so a short stale limit would fire before the memory check.
        [DataRow("memory-limit", "memory", 60, false, 0, "code=" + Killed + " reason=memory", 2, 0, DisplayName = "memory-limit")]
        // A mutant can make the code start one process after another, while the Editor itself stays small.
        [DataRow("child-memory-limit", "child-memory", 20, false, 0, "code=" + Killed + " reason=memory", 2, 0, DisplayName = "child-memory-limit")]
        [DataRow("crash-after-heartbeat", "crash", 3, false, 0, "code=139 reason=exited", 2, 0, DisplayName = "crash-after-heartbeat")]
        // An Editor that finds the project still open waits and launches once more, under the same attempt number.
        [DataRow("project-locked", "locked", 3, false, 0, "", 2, 0, DisplayName = "project-locked")]
        [DataRow("project-locked-twice", "locked-twice", 3, false, 6, "", 2, 1, DisplayName = "project-locked-twice")]
        [DataRow("no-heartbeat", "no-heartbeat", 3, false, 6, "", 1, 1, DisplayName = "no-heartbeat")]
        [DataRow("startup-timeout", "startup-hang", 3, false, 6, "", 1, 1, DisplayName = "startup-timeout")]
        // A crash can be over with the next launch, unlike a project that does not compile.
        [DataRow("crash-at-start-not-prepared", "crash-at-start", 3, false, 0, "", 2, 0, DisplayName = "crash-at-start-not-prepared")]
        [DataRow("crash-after-prepare", "crash-after-prepare", 3, false, 0, "", 3, 0, DisplayName = "crash-after-prepare")]
        [DataRow("always-crash-at-start-not-prepared", "always-crash-at-start", 3, false, 6, "", 3, 0, DisplayName = "always-crash-at-start-not-prepared")]
        // An Editor that finds the project open ends like one that crashed too, but the other Editor stays open.
        [DataRow("project-locked-twice-not-prepared", "locked-twice", 3, false, 6, "", 2, 0, DisplayName = "project-locked-twice-not-prepared")]
        [DataRow("no-heartbeat-not-prepared", "no-heartbeat", 3, false, 6, "", 1, 0, DisplayName = "no-heartbeat-not-prepared")]
        [DataRow("no-license-not-prepared", "no-license", 3, false, 6, "", 1, 0, DisplayName = "no-license-not-prepared")]
        // An Editor that the watchdog kills ends like one that crashed, but it has already taken the whole time limit.
        [DataRow("startup-timeout-not-prepared", "startup-hang", 3, false, 6, "", 1, 0, DisplayName = "startup-timeout-not-prepared")]
        // The Editor died while the worker changed the files. The next one could only refuse the half-prepared session.
        [DataRow("crash-while-preparing", "crash-at-start", 3, false, 6, "", 1, 1, DisplayName = "crash-while-preparing")]
        // With results to lose, an Editor that hangs while it starts is launched again, and the next one still learns how the last
        // one that ran had ended.
        [DataRow("startup-timeout-after-results", "startup-hang-after-results", 3, false, 0, "code=8 reason=exited", 3, 0, DisplayName = "startup-timeout-after-results")]
        [DataRow("no-heartbeat-after-results", "never-starts-after-results", 3, false, 6, "code=8 reason=exited", 4, 1, DisplayName = "no-heartbeat-after-results")]
        [DataRow("no-progress-limit", "always-crash", 3, false, 2, "code=139 reason=exited", 3, 1, DisplayName = "no-progress-limit")]
        [DataRow("progress-keeps-relaunching", "progress-crash", 3, false, 0, "code=139 reason=exited", 13, 0, DisplayName = "progress-keeps-relaunching")]
        // A restore that fails leaves the manifest, so the files can be restored later.
        [DataRow("restore-conflict", "runner-error", 3, false, 7, "", 1, 0, DisplayName = "restore-conflict")]
        [DataRow("restore-without-command", "runner-error", 3, false, 7, "", 1, 0, DisplayName = "restore-without-command")]
        // An Editor that rejects an option exits with 4 before its heartbeat; 4 means fatal with or without one.
        [DataRow("option-rejected", "fatal-before-heartbeat", 3, false, 4, "", 1, 1, DisplayName = "option-rejected")]
        // Only a 5 without a heartbeat is the preparing launch; after a heartbeat it is a crash in the middle of a mutant.
        [DataRow("prepared-after-heartbeat", "prepared-after-heartbeat", 3, false, 0, "code=5 reason=exited", 2, 0, DisplayName = "prepared-after-heartbeat")]
        public void Watchdog_EndsAsExpected(
            string name,
            string fakeCase,
            int staleSeconds,
            bool stopAfterPrepare,
            int expectedExitCode,
            string expectedLastExit,
            int expectedLaunches,
            int expectedRestores)
        {
            IWatchdogUnderTest watchdog = CreateWatchdog();
            string root = NewTemporaryFolder();
            try
            {
                string project = Path.Combine(root, "project");
                string output = Path.Combine(root, "output");
                string session = PrepareSession(project);
                if (name == "restore-without-command")
                {
                    File.Delete(Path.Combine(session, "worker-command.txt"));
                }

                if (name.EndsWith("-not-prepared", StringComparison.Ordinal))
                {
                    File.Delete(Path.Combine(session, "manifest.json"));
                }

                Dictionary<string, string> environment = new Dictionary<string, string>
                {
                    ["FAKE_UNITY_CASE"] = fakeCase,
                    ["FAKE_WORKER_RESULT"] = name == "restore-conflict" ? "conflict" : "",
                };
                int exitCode = watchdog.Run(
                    RepoPaths.FakeUnity(),
                    project,
                    output,
                    staleSeconds,
                    GraceSeconds,
                    MemoryLimitMb,
                    stopAfterPrepare,
                    new[] { "-batchmode", "-projectPath", project },
                    environment);

                List<string> problems = new List<string>();
                Check(problems, "the exit code", exitCode.ToString(), expectedExitCode.ToString());
                Check(problems, "last-exit", ReadOrEmpty(Path.Combine(session, "last-exit")), expectedLastExit.Replace(Killed, KilledCode.ToString()));
                Check(problems, "the number of launches", ReadOrEmpty(Path.Combine(session, "fake-count")), expectedLaunches.ToString());
                Check(problems, "the number of restores", CountRestores(session).ToString(), expectedRestores.ToString());
                if (expectedExitCode == 7)
                {
                    Check(problems, "the manifest after a failed restore", File.Exists(Path.Combine(session, "manifest.json")).ToString(), "True");
                }

                string? leftover = StopLeftoverChild(session);
                if (leftover != null)
                {
                    problems.Add(leftover);
                }

                if (problems.Count > 0)
                {
                    Assert.Fail(string.Join("\n", problems) + "\nwatchdog.log:\n" + ReadOrEmpty(Path.Combine(output, "watchdog.log")));
                }
            }
            finally
            {
                DeleteQuietly(root);
            }
        }

        /// <summary>
        /// A watchdog started on an output folder that already holds attempt logs goes on numbering after them, so the
        /// earlier Editor logs are kept.
        /// </summary>
        [TestMethod]
        public void AttemptLogs_ContinueAfterAnEarlierWatchdog()
        {
            IWatchdogUnderTest watchdog = CreateWatchdog();
            string root = NewTemporaryFolder();
            try
            {
                string project = Path.Combine(root, "project");
                string output = Path.Combine(root, "output");
                string session = PrepareSession(project);
                Dictionary<string, string> environment = new Dictionary<string, string>
                {
                    ["FAKE_UNITY_CASE"] = "done-marker",
                    ["FAKE_WORKER_RESULT"] = "",
                };
                string[] arguments = { "-batchmode", "-projectPath", project };

                watchdog.Run(RepoPaths.FakeUnity(), project, output, 3, GraceSeconds, MemoryLimitMb, false, arguments, environment).ShouldBe(0);
                File.Delete(Path.Combine(session, "done"));
                File.Delete(Path.Combine(session, "fake-count"));
                watchdog.Run(RepoPaths.FakeUnity(), project, output, 3, GraceSeconds, MemoryLimitMb, false, arguments, environment).ShouldBe(0);

                string log = ReadOrEmpty(Path.Combine(output, "watchdog.log"));
                Assert.IsTrue(File.Exists(Path.Combine(output, "unity-attempt1.log")), log);
                Assert.IsTrue(File.Exists(Path.Combine(output, "unity-attempt2.log")), log);
                Assert.IsTrue(log.Contains("attempt 2:"), log);
            }
            finally
            {
                DeleteQuietly(root);
            }
        }

        private static string PrepareSession(string project)
        {
            string session = Path.Combine(project, "Library", "UniMutation", "session");
            Directory.CreateDirectory(session);
            File.WriteAllText(Path.Combine(session, "manifest.json"), "");
            File.WriteAllLines(Path.Combine(session, "worker-command.txt"), new[] { RepoPaths.FakeUnity(), "worker" });
            return session;
        }

        private static void Check(List<string> problems, string what, string actual, string expected)
        {
            if (actual != expected)
            {
                problems.Add(what + " is '" + actual + "', expected '" + expected + "'");
            }
        }

        private static string ReadOrEmpty(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
        }

        private static int CountRestores(string session)
        {
            string path = Path.Combine(session, "fake-restored");
            return File.Exists(path) ? File.ReadAllLines(path).Count(line => line == "restored") : 0;
        }

        /// <summary>
        /// Returns a problem when the child the fake Editor started outlived the Editor, after killing it.
        /// </summary>
        private static string? StopLeftoverChild(string session)
        {
            string path = Path.Combine(session, "child-pid");
            if (!File.Exists(path))
            {
                return null;
            }

            int id = int.Parse(File.ReadAllText(path).Trim());
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsRunning(id))
                {
                    return null;
                }

                Thread.Sleep(200);
            }

            try
            {
                using Process child = Process.GetProcessById(id);
                child.Kill(true);
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            return "the process the Editor started is still running";
        }

        private static bool IsRunning(int id)
        {
            try
            {
                using Process process = Process.GetProcessById(id);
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

        private static string NewTemporaryFolder()
        {
            string path = Path.Combine(Path.GetTempPath(), "unimutation-launcher-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void DeleteQuietly(string path)
        {
            try
            {
                Directory.Delete(path, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
