using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class EditorArgumentsTests
    {
        /// <summary>
        /// --nographics reaches the Editor of every command that launches one, and is absent without the flag.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("resume")]
        [DataRow("dry-run")]
        public void NoGraphics_IsPassedToTheEditor(string command)
        {
            string[] with = EditorArguments(command, true);
            string[] without = EditorArguments(command, false);

            with.ShouldContain("-nographics");
            with.ShouldContain("-batchmode");
            without.ShouldNotContain("-nographics");
        }

        /// <summary>
        /// The Editor of every command that launches one runs with Burst compilation off, so the mutant switch in a
        /// Burst job runs as managed code instead of failing Burst's compilation.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("resume")]
        [DataRow("dry-run")]
        public void BurstCompilation_IsDisabledInTheEditor(string command)
        {
            string[] arguments = EditorArguments(command, false);

            arguments.ShouldContain("--burst-disable-compilation");
        }

        private static string[] EditorArguments(string command, bool noGraphics)
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            if (command == "resume")
            {
                Directory.CreateDirectory(fixture.Session);
            }

            string[] args = command == "resume"
                ? new[] { command }
                : new[] { command, "--target", "T", "--tests", "U", "--output", Path.Combine(fixture.Root, "out") };
            if (noGraphics)
            {
                args = Append(args, "--nographics");
            }

            LauncherResult result = fixture.Run(args);
            result.Code.ShouldBe(0, result.ToString());
            return fixture.ReadFakeArgs();
        }

        private static string[] Append(string[] args, string extra)
        {
            string[] longer = new string[args.Length + 1];
            args.CopyTo(longer, 0);
            longer[args.Length] = extra;
            return longer;
        }
    }
}
