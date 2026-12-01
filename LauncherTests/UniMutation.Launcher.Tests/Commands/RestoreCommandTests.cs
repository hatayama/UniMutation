using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class RestoreCommandTests
    {
        /// <summary>
        /// restore needs --unity like every command, since the entry scripts build the launcher with that Unity.
        /// </summary>
        [TestMethod]
        public void Restore_WithoutUnity_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.RunRaw("restore", "--project", fixture.Project);

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("restore needs --unity");
        }

        /// <summary>
        /// A session without a manifest has nothing mutated; restore removes it and exits 0.
        /// </summary>
        [TestMethod]
        public void Restore_NoManifest_RemovesTheSessionAndExits0()
        {
            using LauncherFixture fixture = new LauncherFixture();
            Directory.CreateDirectory(fixture.Session);

            LauncherResult result = fixture.Run("restore");

            result.Code.ShouldBe(0, result.ToString());
            result.Output.ShouldContain("nothing to restore");
            Directory.Exists(fixture.Session).ShouldBeFalse();
        }

        /// <summary>
        /// A manifest without the worker's command cannot be restored; restore exits 7 and keeps the session.
        /// </summary>
        [TestMethod]
        public void Restore_NoWorkerCommand_Exits7()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.MutatedSession();
            File.Delete(Path.Combine(fixture.Session, "worker-command.txt"));

            LauncherResult result = fixture.Run("restore");

            result.Code.ShouldBe(7, result.ToString());
            File.Exists(Path.Combine(fixture.Session, "manifest.json")).ShouldBeTrue();
        }

        /// <summary>
        /// A worker that fails to restore leaves the session for another try, and restore exits 7.
        /// </summary>
        [TestMethod]
        public void Restore_WorkerFails_Exits7AndKeepsTheSession()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.MutatedSession();
            fixture.SetEnvironment("FAKE_WORKER_RESULT", "conflict");

            LauncherResult result = fixture.Run("restore");

            result.Code.ShouldBe(7, result.ToString());
            result.Errors.ShouldContain("restore exited 5");
            File.Exists(Path.Combine(fixture.Session, "manifest.json")).ShouldBeTrue();
        }

        /// <summary>
        /// A worker that restores the files lets restore remove the session and exit 0.
        /// </summary>
        [TestMethod]
        public void Restore_WorkerSucceeds_RemovesTheSessionAndExits0()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.MutatedSession();

            LauncherResult result = fixture.Run("restore");

            result.Code.ShouldBe(0, result.ToString());
            result.Output.ShouldContain("restored the project's files");
            Directory.Exists(fixture.Session).ShouldBeFalse();
        }
    }
}
