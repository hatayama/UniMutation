using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// The watchdog on a computer that sleeps for hours soon after the Editor was launched. The Editor cannot do anything in that time.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class SleepingComputerTests
    {
        private const long SleptSeconds = 5000;

        /// <summary>
        /// The Editor goes on after the sleep, so it is not killed. Otherwise the mutant that was running would count as a timeout.
        /// </summary>
        [TestMethod]
        // The runner was in the middle of a mutant.
        [DataRow("slow-test")]
        // The Editor was still starting.
        [DataRow("slow-start")]
        public void Run_ComputerSleeps_KeepsTheEditor(string fakeCase)
        {
            using LauncherFixture fixture = new LauncherFixture();

            int code = RunWithASleep(fixture, fakeCase);

            code.ShouldBe(0);
            fixture.FakeLaunches.ShouldBe(1);
        }

        /// <summary>
        /// An Editor that does not answer after the sleep either is frozen, and a new one goes on.
        /// </summary>
        [TestMethod]
        public void Run_EditorIsFrozenAfterTheSleep_LaunchesANewOne()
        {
            using LauncherFixture fixture = new LauncherFixture();

            int code = RunWithASleep(fixture, "stale");

            code.ShouldBe(0);
            fixture.FakeLaunches.ShouldBe(2);
        }

        /// <summary>
        /// An Editor that has not started the run says nothing when the computer slept meanwhile, so another one is launched. That one says
        /// how the run goes on, because the computer has not slept again.
        /// </summary>
        [TestMethod]
        [DataRow("gives-up-at-start", 0)]
        // It ends before the watchdog has looked at the time.
        [DataRow("no-heartbeat", 6)]
        public void Run_EditorDoesNotStartInTheSleep_LaunchesAnotherOne(string fakeCase, int expectedCode)
        {
            using LauncherFixture fixture = new LauncherFixture();

            int code = RunWithASleep(fixture, fakeCase);

            code.ShouldBe(expectedCode);
            fixture.FakeLaunches.ShouldBe(2);
        }

        private static int RunWithASleep(LauncherFixture fixture, string fakeCase)
        {
            fixture.SetEnvironment("FAKE_UNITY_CASE", fakeCase);
            WatchdogSettings settings = new WatchdogSettings(
                fixture.Unity, fixture.Project, Path.Combine(fixture.Root, "output"), 3, 10, 256, false, new[] { "-projectPath", fixture.Project });

            // The fake Unity writes this file as soon as it runs, and the watchdog looks at the time again two seconds later.
            string launched = Path.Combine(fixture.Session, "fake-count");
            long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (File.Exists(launched) ? SleptSeconds : 0);
            return new global::UniMutation.Launcher.Watchdog(settings, TextWriter.Null, fixture.Stop, Now).Run();
        }
    }
}
