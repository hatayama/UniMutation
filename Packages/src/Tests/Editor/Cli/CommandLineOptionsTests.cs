using System;
using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Cli;

namespace UniMutation.Editor.Tests.Cli
{
    public class CommandLineOptionsTests
    {
        private static readonly string Output = "/project/Library/UniMutation/reports/run";

        /// <summary>
        /// Unity's own arguments are skipped, and without UniMutation's the limits take their defaults and it is not a
        /// dry run.
        /// </summary>
        [Test]
        public void Parse_OnlyUnityArguments_UsesDefaults()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[]
            {
                "/Applications/Unity/Unity.app/Contents/MacOS/Unity", "-batchmode", "-projectPath", "/project",
                "-executeMethod", "UniMutation.Editor.UniMutationCommand.Run",
            });

            Assert.That(options.GuardSeconds, Is.EqualTo(2));
            Assert.That(options.RunSeconds, Is.EqualTo(20));
            Assert.That(options.LogLimit, Is.EqualTo(10000));
            Assert.That(options.DryRun, Is.False);
        }

        /// <summary>
        /// Every option is read, wherever it sits among Unity's arguments, and the test assemblies are split at commas.
        /// </summary>
        [Test]
        public void Parse_AllOptions_ReadsEach()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[]
            {
                "-batchmode", "-uniMutationTarget", "Game.Core", "-projectPath", "/project",
                "-uniMutationTests", "Game.Core.Tests,Game.Other.Tests", "-uniMutationOutput", Output,
                "-uniMutationGuardSeconds", "3", "-uniMutationRunSeconds", "40", "-uniMutationLogLimit", "500",
                "-uniMutationDryRun",
            });

            Assert.That(options.RequireTarget(), Is.EqualTo("Game.Core"));
            Assert.That(options.RequireTests(), Is.EqualTo(new List<string> { "Game.Core.Tests", "Game.Other.Tests" }));
            Assert.That(options.RequireOutput(), Is.EqualTo(Output));
            Assert.That(options.GuardSeconds, Is.EqualTo(3));
            Assert.That(options.RunSeconds, Is.EqualTo(40));
            Assert.That(options.LogLimit, Is.EqualTo(500));
            Assert.That(options.DryRun, Is.True);
        }

        /// <summary>
        /// A limit must be a whole number of at least 1.
        /// </summary>
        [TestCase("-uniMutationGuardSeconds", "0")]
        [TestCase("-uniMutationRunSeconds", "-5")]
        [TestCase("-uniMutationLogLimit", "ten")]
        [TestCase("-uniMutationGuardSeconds", "1.5")]
        public void Parse_LimitNotPositiveWholeNumber_Throws(string name, string value)
        {
            Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(new[] { name, value }));
        }

        /// <summary>
        /// An option that takes a value but has none, at the end or followed by another option, is rejected instead
        /// of taking the next option as its value.
        /// </summary>
        [TestCase("-uniMutationTarget")]
        [TestCase("-uniMutationTarget -uniMutationDryRun")]
        [TestCase("-uniMutationOutput -batchmode")]
        [TestCase("-uniMutationLogLimit")]
        public void Parse_ValueMissing_Throws(string args)
        {
            Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(args.Split(' ')));
        }

        /// <summary>
        /// A misspelled UniMutation option is rejected rather than ignored, so a typo cannot silently fall back to a
        /// default; an option given twice is rejected too.
        /// </summary>
        [TestCase("-uniMutationTargets Game.Core")]
        [TestCase("-uniMutationDryrun")]
        [TestCase("-uniMutationTarget A -uniMutationTarget B")]
        public void Parse_UnknownOrRepeatedOption_Throws(string args)
        {
            Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(args.Split(' ')));
        }

        /// <summary>
        /// The output folder must be an absolute path, and the test assembly list must not have empty or blank names.
        /// </summary>
        [TestCase("-uniMutationOutput reports/run")]
        [TestCase("-uniMutationTests A,,B")]
        [TestCase("-uniMutationTests A,\t")]
        public void Parse_BadValue_Throws(string args)
        {
            Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(args.Split(' ')));
        }

        /// <summary>
        /// The target, tests and output are checked only where they are needed, and each one's absence is an error
        /// there.
        /// </summary>
        [Test]
        public void Require_Missing_Throws()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[] { "-batchmode" });

            Assert.Throws<ArgumentException>(() => options.RequireTarget());
            Assert.Throws<ArgumentException>(() => options.RequireTests());
            Assert.Throws<ArgumentException>(() => options.RequireOutput());
        }
    }
}
