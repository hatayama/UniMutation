using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class CheckCommandTests
    {
        /// <summary>
        /// check says ready for arguments run would accept, without creating the output folder or launching Unity.
        /// </summary>
        [TestMethod]
        public void Check_Ready_Exits0WithoutCreatingTheOutput()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.Run("check", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(0, result.ToString());
            result.Output.ShouldContain("uni-mutation: ready");
            Directory.Exists(output).ShouldBeFalse();
            File.Exists(fixture.FakeArgs).ShouldBeFalse();
        }

        /// <summary>
        /// check refuses a session that is already there, as run would.
        /// </summary>
        [TestMethod]
        public void Check_SessionExists_Exits8()
        {
            using LauncherFixture fixture = new LauncherFixture();
            Directory.CreateDirectory(fixture.Session);

            LauncherResult result = fixture.Run("check", "--target", "T", "--tests", "U");

            result.Code.ShouldBe(8, result.ToString());
        }

        /// <summary>
        /// check refuses an output folder that already holds files, as run would.
        /// </summary>
        [TestMethod]
        public void Check_OutputNotEmpty_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "old.txt"), "");

            LauncherResult result = fixture.Run("check", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(64, result.ToString());
        }

        /// <summary>
        /// check refuses an output folder that cannot be created because a file is in its path, as run would.
        /// </summary>
        [TestMethod]
        public void Check_OutputUnderAFile_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string file = Path.Combine(fixture.Root, "file.txt");
            File.WriteAllText(file, "");

            LauncherResult result = fixture.Run("check", "--target", "T", "--tests", "U", "--output", Path.Combine(file, "out"));

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("cannot be created");
        }

        /// <summary>
        /// check without --target is a usage error, as run would be.
        /// </summary>
        [TestMethod]
        public void Check_MissingTarget_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.Run("check", "--tests", "U");

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("check needs --target");
        }
    }
}
