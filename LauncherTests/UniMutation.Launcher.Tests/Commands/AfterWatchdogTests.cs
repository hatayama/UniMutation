using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Commands;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class AfterWatchdogTests
    {
        /// <summary>
        /// A run prepared with --prepare-only keeps its session for resume, says how to resume, and records no run yet.
        /// </summary>
        [TestMethod]
        public void AfterWatchdog_Prepared_KeepsTheSession()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(fixture.Session);
            StringWriter stdout = new StringWriter();

            int code = AfterWatchdog.Handle(fixture.Context(stdout, TextWriter.Null, "run", "--output", output), 0, output);

            code.ShouldBe(0);
            Directory.Exists(fixture.Session).ShouldBeTrue();
            stdout.ToString().ShouldContain("resume --unity \"" + fixture.Unity + "\"");
            File.Exists(fixture.LastRun).ShouldBeFalse();
        }

        /// <summary>
        /// A finished run moves its session into the output folder and records the exit code and output for the Editor
        /// window, without reopening the Editor unless asked.
        /// </summary>
        [TestMethod]
        public void AfterWatchdog_Done_MovesTheSessionAndWritesTheLastRun()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            Directory.CreateDirectory(fixture.Session);
            File.WriteAllText(Path.Combine(fixture.Session, "done"), "");

            int code = AfterWatchdog.Handle(fixture.Context(TextWriter.Null, TextWriter.Null, "run", "--output", output), 0, output);

            code.ShouldBe(0);
            Directory.Exists(fixture.Session).ShouldBeFalse();
            File.Exists(Path.Combine(output, "session", "done")).ShouldBeTrue();
            AssertLastRun(fixture, 0, output);
            Thread.Sleep(1000);
            File.Exists(fixture.FakeReopened).ShouldBeFalse();
        }

        /// <summary>
        /// A run the watchdog gave up on has its files restored, so its session moves into the output too.
        /// </summary>
        [TestMethod]
        [DataRow(2)]
        [DataRow(4)]
        [DataRow(6)]
        public void AfterWatchdog_GaveUp_MovesTheSession(int watchdogCode)
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            Directory.CreateDirectory(fixture.Session);

            int code = AfterWatchdog.Handle(fixture.Context(TextWriter.Null, TextWriter.Null, "run", "--output", output), watchdogCode, output);

            code.ShouldBe(watchdogCode);
            Directory.Exists(fixture.Session).ShouldBeFalse();
            Directory.Exists(Path.Combine(output, "session")).ShouldBeTrue();
            AssertLastRun(fixture, watchdogCode, output);
        }

        /// <summary>
        /// A run whose files could not be restored keeps its session for restore and says how to run it.
        /// </summary>
        [TestMethod]
        public void AfterWatchdog_NotRestored_KeepsTheSession()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            fixture.MutatedSession();
            StringWriter stderr = new StringWriter();

            int code = AfterWatchdog.Handle(fixture.Context(TextWriter.Null, stderr, "run", "--output", output), 7, output);

            code.ShouldBe(7);
            File.Exists(Path.Combine(fixture.Session, "manifest.json")).ShouldBeTrue();
            stderr.ToString().ShouldContain("restore --unity \"" + fixture.Unity + "\"");
            AssertLastRun(fixture, 7, output);
        }

        /// <summary>
        /// With --reopen-editor the Editor is started again on the project, asked to show the last run.
        /// </summary>
        [TestMethod]
        public void AfterWatchdog_ReopenEditor_LaunchesTheEditor()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            Directory.CreateDirectory(fixture.Session);
            File.WriteAllText(Path.Combine(fixture.Session, "done"), "");

            AfterWatchdog.Handle(fixture.Context(TextWriter.Null, TextWriter.Null, "run", "--output", output, "--reopen-editor"), 0, output);

            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (!File.Exists(fixture.FakeReopened) && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(100);
            }

            File.Exists(fixture.FakeReopened).ShouldBeTrue();
        }

        private static void AssertLastRun(LauncherFixture fixture, int exitCode, string output)
        {
            using JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun));
            lastRun.RootElement.GetProperty("exitCode").GetInt32().ShouldBe(exitCode);
            lastRun.RootElement.GetProperty("outputDirectory").GetString().ShouldBe(output);
            lastRun.RootElement.GetProperty("finishedAtUtc").GetString().ShouldNotBeNullOrEmpty();
            lastRun.RootElement.GetProperty("message").GetString().ShouldBe("");
        }
    }
}
