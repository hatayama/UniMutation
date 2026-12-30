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
        /// --only-missed reaches the Editor of a run and of a dry run as an absolute path, also when it is given relative to the
        /// current folder, and without it the Editor gets none.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("dry-run")]
        public void OnlyMissed_IsPassedToTheEditorAsAnAbsolutePath(string command)
        {
            string report = Path.Combine(Path.GetTempPath(), "unimutation-report-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(report);
            try
            {
                File.WriteAllText(Path.Combine(report, "outcomes.tsv"), "");
                string given = Path.GetRelativePath(Directory.GetCurrentDirectory(), report) + Path.DirectorySeparatorChar;

                string[] with = EditorArguments(command, "--only-missed", given);
                string[] without = EditorArguments(command);

                with[Array.IndexOf(with, "-uniMutationOnlyMissed") + 1].ShouldBe(Path.GetFullPath(report));
                without.ShouldNotContain("-uniMutationOnlyMissed");
            }
            finally
            {
                Directory.Delete(report, true);
            }
        }

        /// <summary>
        /// --only-missed with a folder that holds no report is a usage error, before an Editor is launched or a folder for the output
        /// is made.
        /// </summary>
        [TestMethod]
        [DataRow("run")]
        [DataRow("dry-run")]
        [DataRow("check")]
        public void OnlyMissedWithoutAReport_LaunchesNoEditor(string command)
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-args");
            string output = Path.Combine(fixture.Root, "out");
            string missing = Path.Combine(fixture.Root, "no-report");

            LauncherResult result = fixture.Run(command, "--target", "T", "--tests", "U", "--output", output, "--only-missed", missing);

            result.Code.ShouldBe(64, result.ToString());
            result.ToString().ShouldContain("--only-missed needs the output folder of a finished run, with its outcomes.tsv: " + missing);
            Directory.Exists(output).ShouldBeFalse();
        }

        /// <summary>
        /// --exclude and --exclude-code reach the Editor of a run and of a dry run as one argument each, whatever characters the
        /// regular expression has, and without them the Editor gets none.
        /// </summary>
        [TestMethod]
        [DataRow("run", "--exclude", "-uniMutationExclude")]
        [DataRow("dry-run", "--exclude", "-uniMutationExclude")]
        [DataRow("run", "--exclude-code", "-uniMutationExcludeCode")]
        [DataRow("dry-run", "--exclude-code", "-uniMutationExcludeCode")]
        public void Exclude_IsPassedToTheEditor(string command, string option, string editorOption)
        {
            const string Exclude = @"/Generated Code/|\.g\.cs$";
            string[] with = EditorArguments(command, option, Exclude);
            string[] without = EditorArguments(command);

            with[Array.IndexOf(with, editorOption) + 1].ShouldBe(Exclude);
            without.ShouldNotContain(editorOption);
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
