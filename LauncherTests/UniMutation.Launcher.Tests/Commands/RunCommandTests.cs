using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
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
    }
}
