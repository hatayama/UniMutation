using System;
using System.IO;
using System.Linq;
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
            string[] with = EditorArguments(command, "--nographics");
            string[] without = EditorArguments(command);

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
            string[] arguments = EditorArguments(command);

            arguments.ShouldContain("--burst-disable-compilation");
        }

        /// <summary>
        /// --since reaches the Editor of a run and of a dry run as given, and without it the Editor gets no revision and
        /// mutates the whole target.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("dry-run")]
        public void Since_IsPassedToTheEditor(string command)
        {
            string[] with = EditorArguments(command, "--since", "origin/main");
            string[] without = EditorArguments(command);

            with[Array.IndexOf(with, "-uniMutationSince") + 1].ShouldBe("origin/main");
            without.ShouldNotContain("-uniMutationSince");
        }

        /// <summary>
        /// --exclude reaches the Editor of a run and of a dry run as one argument, whatever characters the regular expression
        /// has, and without it the Editor gets none.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("dry-run")]
        public void Exclude_IsPassedToTheEditor(string command)
        {
            const string Exclude = @"/Generated Code/|\.g\.cs$";
            string[] with = EditorArguments(command, "--exclude", Exclude);
            string[] without = EditorArguments(command);

            with[Array.IndexOf(with, "-uniMutationExclude") + 1].ShouldBe(Exclude);
            without.ShouldNotContain("-uniMutationExclude");
        }

        /// <summary>
        /// --test-filter reaches the Editor of a run as one argument, whatever characters the regular expression has, and
        /// without it the Editor gets no filter and runs all the tests.
        /// </summary>
        [TestMethod]
        public void TestFilter_IsPassedToTheEditorOfARun()
        {
            const string Filter = @"^Game\.Core (Math|Text)\w+$;!Slow""x""";
            string[] with = EditorArguments("run", "--test-filter", Filter);
            string[] without = EditorArguments("run");

            with[Array.IndexOf(with, "-uniMutationTestFilter") + 1].ShouldBe(Filter);
            without.ShouldNotContain("-uniMutationTestFilter");
        }

        /// <summary>
        /// --find-useless-tests reaches the Editor of a run, and without it the Editor runs every mutant.
        /// </summary>
        [TestMethod]
        public void FindUselessTests_IsPassedToTheEditorOfARun()
        {
            EditorArguments("run", "--find-useless-tests").ShouldContain("-uniMutationFindUselessTests");
            EditorArguments("run").ShouldNotContain("-uniMutationFindUselessTests");
        }

        private static string[] EditorArguments(string command, params string[] options)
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
            LauncherResult result = fixture.Run(args.Concat(options).ToArray());
            result.Code.ShouldBe(0, result.ToString());
            return fixture.ReadFakeArgs();
        }
    }
}
