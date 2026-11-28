using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class DryRunCommandTests
    {
        /// <summary>
        /// dry-run without --target is a usage error.
        /// </summary>
        [TestMethod]
        public void DryRun_MissingTarget_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.Run("dry-run", "--tests", "U");

            result.Code.ShouldBe(64, result.ToString());
            result.Errors.ShouldContain("dry-run needs --target");
        }

        /// <summary>
        /// dry-run refuses an output folder that already holds files.
        /// </summary>
        [TestMethod]
        public void DryRun_OutputNotEmpty_Exits64()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "old.txt"), "");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(64, result.ToString());
        }

        /// <summary>
        /// An Editor that exits without running the dry run, such as on a compile error in the project, ends the command
        /// with 6 as for run, not with Unity's own exit code, and points at its log, where Unity wrote why.
        /// </summary>
        [TestMethod]
        public void DryRun_EditorDidNotStartIt_EndsWithNotStartedAndPointsAtItsLog()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "no-heartbeat");
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(6, result.ToString());
            result.Errors.ShouldContain("uni-mutation: see the Editor's log: " + Path.Combine(output, "unity-dry-run.log"));
        }

        /// <summary>
        /// dry-run ends with the Editor's fatal exit code, so a failed dry run fails the command.
        /// </summary>
        [TestMethod]
        public void DryRun_ReturnsTheEditorsExitCode()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "runner-error");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(4, result.ToString());
        }

        /// <summary>
        /// A finished dry run says how many mutants it found of each status, as the window does.
        /// </summary>
        [TestMethod]
        public void DryRun_Finished_ShowsTheCountOfEachStatus()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "dry-run-table");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(0, result.ToString());
            result.Output.ShouldContain("uni-mutation: mutants: 4 (CompileError 1, Ignored 1, Pending 2)");
        }

        /// <summary>
        /// A dry run the Editor stopped with a fatal error shows the reason the Editor logged, without its stack trace.
        /// </summary>
        [TestMethod]
        public void DryRun_FatalError_ShowsTheReason()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "fatal-with-reason");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"));

            result.Code.ShouldBe(4, result.ToString());
            result.Errors.ShouldContain("uni-mutation: the dry run stopped: test assembly not found: NoSuchTests");
            result.Errors.ShouldNotContain("UnityEngine.Debug");
        }

        /// <summary>
        /// An Editor that ends the dry run with 0 has written the table; one that has not broke that promise, and the
        /// dry run must not pass for a finished one.
        /// </summary>
        [TestMethod]
        public void DryRun_FinishedWithoutATable_Throws()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "done-marker");

            Should.Throw<InvalidDataException>(
                () => fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out")));
        }

        /// <summary>
        /// The dry run's single Editor gets the dry-run flag and writes its log into the output folder.
        /// </summary>
        [TestMethod]
        public void DryRun_PassesTheDryRunFlagAndItsLog()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            string output = Path.Combine(fixture.Root, "out");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", output);

            result.Code.ShouldBe(0, result.ToString());
            string[] args = fixture.ReadFakeArgs();
            args.ShouldContain("-uniMutationDryRun");
            args.ShouldContain(Path.Combine(output, "unity-dry-run.log"));
            args[System.Array.IndexOf(args, "-uniMutationTarget") + 1].ShouldBe("T");
        }

        /// <summary>
        /// --mutators reaches the dry run's Editor as given, so the listed mutants are the ones a run would use.
        /// </summary>
        [TestMethod]
        public void DryRun_Mutators_ArePassedToTheEditor()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");

            LauncherResult result = fixture.Run("dry-run", "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out"),
                "--mutators", "Equality");

            result.Code.ShouldBe(0, result.ToString());
            string[] args = fixture.ReadFakeArgs();
            args[System.Array.IndexOf(args, "-uniMutationMutators") + 1].ShouldBe("Equality");
        }
    }
}
