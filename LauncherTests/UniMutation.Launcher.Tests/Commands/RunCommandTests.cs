using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class RunCommandTests
    {
        /// <summary>
        /// run refuses an output folder that cannot be created because a file is in its path, without launching Unity.
        /// </summary>
        [TestMethod]
        public void Run_OutputUnderAFile_Exits64WithoutLaunchingUnity()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            string file = Path.Combine(fixture.Root, "file.txt");
            File.WriteAllText(file, "");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(file, "out"));

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("cannot be created");
            File.Exists(fixture.FakeArgs).ShouldBeFalse();
        }

        /// <summary>
        /// Every run launches Unity twice, first to mutate the sources. The log says so, since the end of an attempt with a code
        /// reads as a failure.
        /// </summary>
        [TestMethod]
        public void Run_SourcesPrepared_DoesNotLogItAsAnEndedAttempt()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "prepared");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U");

            result.Code.ShouldBe(0, result.ToString());
            result.Errors.ShouldContain("attempt 1 prepared the mutated sources; launching Unity again to run the tests");
            result.Errors.ShouldNotContain("attempt 1 ended");
            result.Errors.ShouldContain("attempt 2 ended: code 0");
        }

        /// <summary>
        /// run refuses an output folder that the file system does not let it create, such as one in a read-only folder,
        /// as a usage error instead of failing with the file system's exception.
        /// </summary>
        [TestMethod]
        public void Run_OutputInAReadOnlyFolder_Exits64()
        {
            if (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("Windows has no Unix permissions to make a folder read-only for its owner");
            }

            using LauncherFixture fixture = new LauncherFixture();
            string folder = Path.Combine(fixture.Root, "read-only");
            Directory.CreateDirectory(folder);
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            try
            {
                LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(folder, "out"));

                result.Code.ShouldBe(64, result.ToString());
                result.Errors.ShouldContain("the output folder cannot be created");
            }
            finally
            {
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        /// <summary>
        /// A run from the Editor window (--reopen-editor) that ends before it launches the Editor records how it ended,
        /// with the reason, and opens the Editor again, so the window shows the failure instead of nothing.
        /// </summary>
        [TestMethod]
        [DataRow("output under a file", 64, "cannot be created")]
        [DataRow("session exists", 8, "a session is already in")]
        public void Run_EndsEarlyFromTheWindow_RecordsItAndReopensTheEditor(string cause, int code, string reason)
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = EarlyFailure(fixture, cause);

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", output, "--reopen-editor");

            result.Code.ShouldBe(code, result.ToString());
            using (JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun)))
            {
                lastRun.RootElement.GetProperty("exitCode").GetInt32().ShouldBe(code);
                lastRun.RootElement.GetProperty("message").GetString()!.ShouldContain(reason);
                lastRun.RootElement.GetProperty("finishedAtUtc").GetString().ShouldNotBeNullOrEmpty();
            }

            WaitFor(fixture.FakeReopened).ShouldBeTrue();
        }

        /// <summary>
        /// While a run is going, the previous run's record is gone, so a run whose launcher is killed does not leave the
        /// window showing the previous run as its result.
        /// </summary>
        [TestMethod]
        public void Run_WhileRunning_HasForgottenThePreviousRun()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-last-run");
            fixture.PreviousRunRecord();

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(0, result.ToString());
            File.ReadAllText(fixture.FakeLastRunSeen).ShouldBe("no");
        }

        /// <summary>
        /// A run the Editor stopped with a fatal error shows the reason the Editor logged, without its stack trace.
        /// </summary>
        [TestMethod]
        public void Run_FatalError_ShowsTheReason()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "fatal-with-reason");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(4, result.ToString());
            result.Errors.ShouldContain("uni-mutation: the run stopped: test assembly not found: NoSuchTests");
            result.Errors.ShouldNotContain("UnityEngine.Debug");
        }

        /// <summary>
        /// A run from the Editor window that the Editor stopped with a fatal error records the reason for the window,
        /// which has no terminal to show it.
        /// </summary>
        [TestMethod]
        public void Run_FatalErrorFromTheWindow_RecordsTheReason()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "fatal-with-reason");

            LauncherResult result = fixture.Run(
                "run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"), "--reopen-editor");

            result.Code.ShouldBe(4, result.ToString());
            using (JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun)))
            {
                lastRun.RootElement.GetProperty("message").GetString().ShouldBe("test assembly not found: NoSuchTests");
            }
        }

        /// <summary>
        /// A run whose Editor never started it points at that Editor's log, where Unity wrote why, such as a compile
        /// error in the project.
        /// </summary>
        [TestMethod]
        public void Run_EditorDidNotStartTheRun_PointsAtItsLog()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "no-heartbeat");
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(6, result.ToString());
            string log = Path.Combine(output, "unity-attempt1.log");
            result.Errors.ShouldContain("uni-mutation: see the Editor's log: " + log);
            using (JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun)))
            {
                lastRun.RootElement.GetProperty("message").GetString().ShouldBe("See the Editor's log: " + log);
            }
        }

        /// <summary>
        /// When the Editor cannot be launched again after it prepared the run, the log of the launch that prepared it is
        /// not shown as the reason: it says nothing about why the next launch did not start.
        /// </summary>
        [TestMethod]
        public void Run_EditorCouldNotBeLaunchedAgain_DoesNotPointAtTheEarlierLaunchsLog()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "vanish-after-prepare");
            string unity = fixture.CopyOfUnity();

            LauncherResult result = fixture.RunRaw(
                "run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"), "--unity", unity, "--project", fixture.Project);

            result.Code.ShouldBe(6, result.ToString());
            result.Errors.ShouldContain("could not launch");
            result.Errors.ShouldNotContain("see the Editor's log");
        }

        /// <summary>
        /// The reason is read from the log of the launch that stopped, not from the one that prepared the run.
        /// </summary>
        [TestMethod]
        public void Run_FatalErrorAfterPreparing_ShowsTheReasonOfThatLaunch()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "fatal-after-prepare");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(4, result.ToString());
            result.Errors.ShouldContain("uni-mutation: the run stopped: test assembly not found: NoSuchTests");
        }

        /// <summary>
        /// A run from the Editor window that ends before it launches the Editor still waits for the window's Editor to
        /// close before it records the end and opens the project again, so no second Editor opens the project.
        /// </summary>
        [TestMethod]
        [DataRow("output under a file", 64)]
        [DataRow("session exists", 8)]
        public void Run_EndsEarlyFromTheWindow_WaitsForTheEditorToClose(string cause, int code)
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = EarlyFailure(fixture, cause);
            using Process sleeper = Process.Start(fixture.Unity, "sleep");
            DateTime killedAt = DateTime.MaxValue;
            Task killer = Task.Run(() =>
            {
                Thread.Sleep(3000);
                killedAt = DateTime.UtcNow;
                sleeper.Kill(true);
            });

            LauncherResult result = fixture.Run(
                "run", "--target", "T", "--tests", "U", "--output", output, "--reopen-editor",
                "--wait-for-pid", sleeper.Id.ToString(CultureInfo.InvariantCulture));
            DateTime returnedAt = DateTime.UtcNow;
            killer.Wait();

            result.Code.ShouldBe(code, result.ToString());
            returnedAt.ShouldBeGreaterThanOrEqualTo(killedAt);
            using (JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun)))
            {
                DateTime finishedAt = DateTime.ParseExact(
                    lastRun.RootElement.GetProperty("finishedAtUtc").GetString()!, "yyyy-MM-dd'T'HH:mm:ss'Z'",
                    CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
                // The file has whole seconds, so the end may read up to a second before the kill.
                finishedAt.ShouldBeGreaterThanOrEqualTo(killedAt.AddSeconds(-1));
            }

            WaitFor(fixture.FakeReopened).ShouldBeTrue();
        }

        /// <summary>
        /// A run from a terminal that ends before it launches the Editor leaves the last run as it was: the terminal
        /// shows the reason.
        /// </summary>
        [TestMethod]
        public void Run_EndsEarlyFromATerminal_LeavesTheLastRun()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = EarlyFailure(fixture, "output under a file");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(64, result.ToString());
            File.Exists(fixture.LastRun).ShouldBeFalse();
        }

        /// <summary>
        /// run refuses to start over a session that is already there, and says how to restore it with the same Unity.
        /// </summary>
        [TestMethod]
        public void Run_SessionExists_Exits8()
        {
            using LauncherFixture fixture = new LauncherFixture();
            Directory.CreateDirectory(fixture.Session);

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U");

            result.Code.ShouldBe(8, result.ToString());
            result.Errors.ShouldContain("restore --unity \"" + fixture.Unity + "\"");
            File.Exists(fixture.FakeArgs).ShouldBeFalse();
        }

        /// <summary>
        /// run refuses an output folder that already holds files, so reports are never mixed.
        /// </summary>
        [TestMethod]
        public void Run_OutputNotEmpty_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "old.txt"), "");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("the output folder is not empty");
        }

        /// <summary>
        /// run without --target is a usage error.
        /// </summary>
        [TestMethod]
        public void Run_MissingTarget_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.Run("run", "--tests", "U");

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("run needs --target");
        }

        /// <summary>
        /// A --project that is not a folder is a usage error.
        /// </summary>
        [TestMethod]
        public void Run_MissingProjectFolder_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.RunRaw(
                "run", "--target", "T", "--tests", "U", "--unity", fixture.Unity, "--project", Path.Combine(fixture.Root, "none"));

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("no project folder at");
        }

        /// <summary>
        /// A run that ends with the done marker moves the session into the output folder and exits 0.
        /// </summary>
        [TestMethod]
        public void Run_Done_MovesTheSessionIntoTheOutput()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(0, result.ToString());
            Directory.Exists(fixture.Session).ShouldBeFalse();
            File.Exists(Path.Combine(output, "session", "done")).ShouldBeTrue();
            result.Output.ShouldContain("uni-mutation: output: " + output);
        }

        /// <summary>
        /// With --wait-for-pid the run starts only after that process has ended.
        /// </summary>
        [TestMethod]
        public void Run_WaitForPid_WaitsForTheProcessToEnd()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            using Process sleeper = Process.Start(fixture.Unity, "sleep");
            DateTime killedAt = DateTime.MaxValue;
            Task killer = Task.Run(() =>
            {
                Thread.Sleep(3000);
                killedAt = DateTime.UtcNow;
                sleeper.Kill(true);
            });

            LauncherResult result = fixture.Run(
                "run", "--target", "T", "--tests", "U", "--output", output, "--wait-for-pid", sleeper.Id.ToString(CultureInfo.InvariantCulture));
            killer.Wait();

            result.Code.ShouldBe(0, result.ToString());
            string start = File.ReadLines(Path.Combine(output, "watchdog.log")).First().Split(' ')[0];
            DateTime startedAt = DateTime.ParseExact(start, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            // The log has whole seconds, so the start may read up to a second before the kill.
            startedAt.ShouldBeGreaterThanOrEqualTo(killedAt.AddSeconds(-1));
        }

        /// <summary>
        /// --mutators reaches the Editor as given, and without it the Editor gets no list and uses its defaults.
        /// </summary>
        [TestMethod]
        public void Run_Mutators_ArePassedToTheEditor()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");

            LauncherResult result = fixture.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"),
                "--mutators", "Math,Arithmetic");

            result.Code.ShouldBe(0, result.ToString());
            string[] args = fixture.ReadFakeArgs();
            args[Array.IndexOf(args, "-uniMutationMutators") + 1].ShouldBe("Math,Arithmetic");

            using LauncherFixture without = new LauncherFixture();
            without.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            without.Run("run", "--target", "T", "--tests", "U", "--output", Path.Combine(without.Root, "out")).Code.ShouldBe(0);
            without.ReadFakeArgs().ShouldNotContain("-uniMutationMutators");
        }

        // Sets up what makes run end before it launches the Editor, and returns the output folder to pass.
        private static string EarlyFailure(LauncherFixture fixture, string cause)
        {
            if (cause == "session exists")
            {
                Directory.CreateDirectory(fixture.Session);
                return Path.Combine(fixture.Root, "out");
            }

            string file = Path.Combine(fixture.Root, "file.txt");
            File.WriteAllText(file, "");
            return Path.Combine(file, "out");
        }

        // The Editor is reopened without waiting for it, so its fake writes the file a moment later.
        private static bool WaitFor(string path)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (!File.Exists(path) && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(100);
            }

            return File.Exists(path);
        }
    }
}
