using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Entry;
using UniMutation.Editor.Settings;

namespace UniMutation.Editor.Tests.Entry
{
    public class LauncherArgumentsTests
    {
        /// <summary>
        /// An empty output folder leaves the choice to the launcher; a chosen one is passed on.
        /// </summary>
        [TestCase("", false)]
        [TestCase("<OUTPUT_DIR>", true)]
        public void ForRun_OutputDirectory(string outputDirectory, bool passed)
        {
            UniMutationSettings settings = Settings();
            settings.outputDirectory = outputDirectory;

            IReadOnlyList<string> args = LauncherArguments.ForRun(settings, "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(ValueOf(args, "--output"), Is.EqualTo(passed ? outputDirectory : null));
        }

        /// <summary>
        /// A chosen output folder is passed without the separators at its end, which Windows PowerShell 5.1 would turn
        /// into an escaped quote that swallows the arguments after it. A root keeps its separator.
        /// </summary>
        [TestCase(@"C:\Mutation reports\", @"C:\Mutation reports")]
        [TestCase(@"C:\Mutation reports\\", @"C:\Mutation reports")]
        [TestCase("/var/mutation reports/", "/var/mutation reports")]
        [TestCase(@"C:\", @"C:\")]
        [TestCase("/", "/")]
        public void ForRun_OutputDirectoryEndingWithASeparator_IsPassedWithoutIt(string outputDirectory, string passed)
        {
            UniMutationSettings settings = Settings();
            settings.outputDirectory = outputDirectory;

            IReadOnlyList<string> args = LauncherArguments.ForRun(settings, "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(ValueOf(args, "--output"), Is.EqualTo(passed));
        }

        /// <summary>
        /// Each number of the options is passed only when it is set: 0 leaves the default of the Editor or the launcher.
        /// </summary>
        [TestCase("guardSeconds", "--guard-seconds", 0)]
        [TestCase("guardSeconds", "--guard-seconds", 3)]
        [TestCase("runSeconds", "--run-seconds", 0)]
        [TestCase("runSeconds", "--run-seconds", 40)]
        [TestCase("logLimit", "--log-limit", 0)]
        [TestCase("logLimit", "--log-limit", 500)]
        [TestCase("staleSeconds", "--stale-seconds", 0)]
        [TestCase("staleSeconds", "--stale-seconds", 60)]
        [TestCase("memoryLimitMb", "--memory-limit-mb", 0)]
        [TestCase("memoryLimitMb", "--memory-limit-mb", 4096)]
        [TestCase("startupSeconds", "--startup-seconds", 0)]
        [TestCase("startupSeconds", "--startup-seconds", 900)]
        public void ForRun_Numbers(string field, string option, int value)
        {
            UniMutationSettings settings = Settings();
            SetNumber(settings, field, value);

            IReadOnlyList<string> args = LauncherArguments.ForRun(settings, "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(ValueOf(args, option), Is.EqualTo(value > 0 ? value.ToString() : null));
            Assert.That(args.Count(argument => argument == option), Is.EqualTo(value > 0 ? 1 : 0));
        }

        /// <summary>
        /// The run starts with the command and the required options, and the tests are joined with commas.
        /// </summary>
        [Test]
        public void ForRun_JoinsTheTests()
        {
            UniMutationSettings settings = Settings();
            settings.tests = new[] { "Game.Core.Tests", "Game.Rules.Tests" };

            IReadOnlyList<string> args = LauncherArguments.ForRun(settings, "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(args.Take(9), Is.EqualTo(new[]
            {
                "run", "--unity", "<UNITY>", "--project", "<PROJECT_ROOT>", "--target", "Game.Core", "--tests", "Game.Core.Tests,Game.Rules.Tests",
            }));
        }

        /// <summary>
        /// The mutator types are always passed, so the run uses the window's choice even when it equals the defaults.
        /// </summary>
        [Test]
        public void ForRun_AlwaysPassesTheMutators()
        {
            UniMutationSettings settings = Settings();
            settings.mutators = new[] { "Arithmetic", "Linq" };

            IReadOnlyList<string> args = LauncherArguments.ForRun(settings, "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(ValueOf(args, "--mutators"), Is.EqualTo("Arithmetic,Linq"));
        }

        /// <summary>
        /// A run from the window waits for this Editor to close and opens the project again when it ends.
        /// </summary>
        [Test]
        public void ForRun_ReopensTheEditorAfterItCloses()
        {
            IReadOnlyList<string> args = LauncherArguments.ForRun(Settings(), "<UNITY>", "<PROJECT_ROOT>", 42);

            Assert.That(args.Skip(args.Count - 3), Is.EqualTo(new[] { "--reopen-editor", "--wait-for-pid", "42" }));
        }

        /// <summary>
        /// The check runs while the Editor stays open, so it neither waits for it nor reopens it.
        /// </summary>
        [Test]
        public void ForCheck_HasNoReopenOrWait()
        {
            IReadOnlyList<string> args = LauncherArguments.ForCheck(Settings(), "<UNITY>", "<PROJECT_ROOT>");

            Assert.That(args[0], Is.EqualTo("check"));
            Assert.That(args, Does.Not.Contain("--reopen-editor"));
            Assert.That(args, Does.Not.Contain("--wait-for-pid"));
            Assert.That(ValueOf(args, "--target"), Is.EqualTo("Game.Core"));
        }

        private static UniMutationSettings Settings()
        {
            return new UniMutationSettings
            {
                target = "Game.Core",
                tests = new[] { "Game.Core.Tests" },
                mutators = new[] { "Arithmetic" },
            };
        }

        // The value after the option, or null when the option is not there.
        private static string ValueOf(IReadOnlyList<string> args, string option)
        {
            List<string> list = args.ToList();
            int index = list.IndexOf(option);
            return index < 0 ? null : list[index + 1];
        }

        private static void SetNumber(UniMutationSettings settings, string field, int value)
        {
            switch (field)
            {
                case "guardSeconds":
                    settings.guardSeconds = value;
                    break;
                case "runSeconds":
                    settings.runSeconds = value;
                    break;
                case "logLimit":
                    settings.logLimit = value;
                    break;
                case "staleSeconds":
                    settings.staleSeconds = value;
                    break;
                case "memoryLimitMb":
                    settings.memoryLimitMb = value;
                    break;
                case "startupSeconds":
                    settings.startupSeconds = value;
                    break;
                default:
                    Assert.Fail("Unknown field " + field);
                    break;
            }
        }
    }
}
