using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    /// <summary>
    /// What a command does when it is asked to stop, as by Ctrl+C, wherever it is at that moment.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class StopTests
    {
        // A command that ignores the request waits for the fake Editor, which hangs for ten minutes.
        private const int LimitMilliseconds = 60000;
        private const int Stopped = 130;
        private static readonly string[] Target = { "--target", "Game", "--tests", "Game.Tests" };

        /// <summary>
        /// A run that is stopped in the middle ends the Editor and what the Editor has started. The session stays, because it can go on,
        /// and the user is told how to go on or to put the files back. What was running has done nothing wrong, so there is no record of
        /// how the Editor ended.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Resume_StoppedInTheMiddle_EndsTheEditorAndKeepsTheSession()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "stale");
            fixture.MutatedSession();
            fixture.StateWithResults();

            LauncherResult result = fixture.RunAndStop(() => InSession(fixture, "child-pid"), 0, "resume", "--stale-seconds", "600");

            result.Code.ShouldBe(Stopped, result.ToString());
            StillRunning(fixture.Session).ShouldBeEmpty();
            InSession(fixture, "manifest.json").ShouldBeTrue();
            InSession(fixture, "fake-restored").ShouldBeFalse();
            InSession(fixture, "last-exit").ShouldBeFalse();
            result.Errors.ShouldContain("uni-mutation resume --unity");
            result.Errors.ShouldContain("uni-mutation restore --unity");
            File.Exists(fixture.LastRun).ShouldBeFalse();
        }

        /// <summary>
        /// Before the project's files are mutated there is nothing to go on with or to put back. The session does not stay, so that the next
        /// run can start.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Run_StoppedBeforeTheFilesAreMutated_LeavesNoSession()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "startup-hang");
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.RunAndStop(
                () => InSession(fixture, "child-pid"), 0, Target.Prepend("run").Append("--output").Append(output).ToArray());

            result.Code.ShouldBe(Stopped, result.ToString());
            StillRunning(Path.Combine(output, "session")).ShouldBeEmpty();
            Directory.Exists(fixture.Session).ShouldBeFalse();
            result.Errors.ShouldNotContain("uni-mutation resume --unity");
        }

        /// <summary>
        /// A run that is stopped while its files are being mutated cannot go on, because the next Editor could only refuse the
        /// half-prepared session. So the files are put back at once.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Resume_StoppedWhileTheFilesAreMutated_RestoresThem()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "startup-hang");
            fixture.MutatedSession();
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.RunAndStop(
                () => InSession(fixture, "child-pid"), 0, "resume");

            result.Code.ShouldBe(Stopped, result.ToString());
            Directory.Exists(fixture.Session).ShouldBeFalse();
            result.Errors.ShouldContain("restored the project's files");
        }

        /// <summary>
        /// Ctrl+C in a terminal also reaches the Editor. Its end can be seen before the launcher is asked to stop. That is not a crash of
        /// the mutant that was running, and no other Editor is launched.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Resume_EditorEndsJustBeforeTheStop_IsNoCrash()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "interrupted");
            fixture.MutatedSession();
            fixture.StateWithResults();

            LauncherResult result = fixture.RunAndStop(() => InSession(fixture, "fake-ended"), 200, "resume");

            result.Code.ShouldBe(Stopped, result.ToString());
            fixture.FakeLaunches.ShouldBe(1);
            InSession(fixture, "last-exit").ShouldBeFalse();
        }

        /// <summary>
        /// The same for a dry run: an Editor that Ctrl+C has ended did not crash, so no other one is launched.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void DryRun_EditorEndsJustBeforeTheStop_IsNotLaunchedAgain()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "interrupted");

            LauncherResult result = fixture.RunAndStop(
                () => InSession(fixture, "fake-ended"),
                200,
                Target.Prepend("dry-run").Append("--output").Append(Path.Combine(fixture.Root, "out")).ToArray());

            result.Code.ShouldBe(Stopped, result.ToString());
            fixture.FakeLaunches.ShouldBe(1);
            result.Errors.ShouldContain("uni-mutation: the dry run was stopped");
        }

        /// <summary>
        /// Once the run is over, only the end of the Editor is still to come. A stop then ends the Editor at once, and the run counts as
        /// finished.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Resume_StoppedAfterTheLastMutant_IsFinished()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "stuck-after-done");
            Directory.CreateDirectory(fixture.Session);
            string output = fixture.StateWithResults();

            LauncherResult result = fixture.RunAndStop(() => InSession(fixture, "child-pid"), 0, "resume");

            result.Code.ShouldBe(0, result.ToString());
            StillRunning(Path.Combine(output, "session")).ShouldBeEmpty();
        }

        /// <summary>
        /// A stop that comes while the files are put back lets that finish, because a restore that is cut off leaves some files mutated.
        /// The run then ends as it would have without the stop.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Resume_StoppedDuringTheRestore_LetsItFinish()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "runner-error");
            fixture.SetEnvironment("FAKE_WORKER_RESULT", "slow");
            fixture.MutatedSession();
            string output = fixture.StateWithResults();

            LauncherResult result = fixture.RunAndStop(() => InSession(fixture, "fake-restoring"), 0, "resume", "--reopen-editor");

            result.Code.ShouldBe(4, result.ToString());
            File.Exists(Path.Combine(output, "session", "fake-restored")).ShouldBeTrue();
            OpensAgain(fixture).ShouldBeFalse();
        }

        /// <summary>
        /// Whoever stops a run from the window may be shutting down the computer, so the project does not open again.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Run_Stopped_DoesNotOpenTheProjectAgain()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "startup-hang");

            LauncherResult result = fixture.RunAndStop(
                () => InSession(fixture, "child-pid"), 0, Target.Prepend("run").Append("--reopen-editor").ToArray());

            result.Code.ShouldBe(Stopped, result.ToString());
            OpensAgain(fixture).ShouldBeFalse();
        }

        /// <summary>
        /// A run that still waits for the window's Editor to close launches nothing when it is stopped.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void Run_StoppedWhileItWaitsForTheWindow_LaunchesNothing()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            fixture.Stop.Request();

            LauncherResult result = fixture.Run(
                Target.Prepend("run").Append("--output").Append(output).Append("--wait-for-pid").Append(Environment.ProcessId.ToString()).ToArray());

            result.Code.ShouldBe(Stopped, result.ToString());
            File.Exists(Path.Combine(output, "unity-attempt1.log")).ShouldBeFalse();
        }

        /// <summary>
        /// A dry run has no watchdog, but its Editor would keep the project locked just the same.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void DryRun_Stopped_EndsTheEditor()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "startup-hang");

            LauncherResult result = fixture.RunAndStop(() => InSession(fixture, "child-pid"), 0, Target.Prepend("dry-run").ToArray());

            result.Code.ShouldBe(Stopped, result.ToString());
            StillRunning(fixture.Session).ShouldBeEmpty();
        }

        /// <summary>
        /// The kill command asks the launcher to stop instead of ending it, so that it can end the Editor first.
        /// </summary>
        [TestMethod]
        [Timeout(LimitMilliseconds)]
        public void KillCommand_RequestsAStop()
        {
            if (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("Windows has no command that sends a signal to one process");
            }

            StopRequest stop = new StopRequest();
            using StopSignals signals = new StopSignals(stop);

            using Process kill = Process.Start("kill", "-TERM " + Environment.ProcessId);

            stop.WaitFor(10000).ShouldBeTrue();
        }

        private static bool InSession(LauncherFixture fixture, string file)
        {
            return File.Exists(Path.Combine(fixture.Session, file));
        }

        // The launcher does not wait for the Editor that it opens, so a sign of that one can come after the launcher has ended.
        private static bool OpensAgain(LauncherFixture fixture)
        {
            return SpinWait.SpinUntil(() => File.Exists(fixture.FakeReopened), 3000);
        }

        // The fake Editor and the process it has started, as long as they run.
        private static int[] StillRunning(string session)
        {
            return new[] { "editor-pid", "child-pid" }
                .Select(file => int.Parse(File.ReadAllText(Path.Combine(session, file)).Trim()))
                .Where(id => Process.GetProcesses().Any(process => process.Id == id))
                .ToArray();
        }
    }
}
