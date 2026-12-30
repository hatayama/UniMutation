using System;
using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Preparation;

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
            Assert.That(options.FindUselessTests, Is.False);
        }

        /// <summary>
        /// Every option is read, wherever it sits among Unity's arguments, and the assemblies are split at commas.
        /// </summary>
        [Test]
        public void Parse_AllOptions_ReadsEach()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[]
            {
                "-batchmode", "-uniMutationTarget", "Game.Core, Game.Other", "-projectPath", "/project",
                "-uniMutationTests", "Game.Core.Tests,Game.Other.Tests", "-uniMutationOutput", Output,
                "-uniMutationGuardSeconds", "3", "-uniMutationRunSeconds", "40", "-uniMutationLogLimit", "500",
                "-uniMutationDryRun", "-uniMutationFindUselessTests",
            });

            Assert.That(options.RequireTargets(), Is.EqualTo(new List<string> { "Game.Core", "Game.Other" }));
            Assert.That(options.RequireTests(), Is.EqualTo(new List<string> { "Game.Core.Tests", "Game.Other.Tests" }));
            Assert.That(options.RequireOutput(), Is.EqualTo(Output));
            Assert.That(options.GuardSeconds, Is.EqualTo(3));
            Assert.That(options.RunSeconds, Is.EqualTo(40));
            Assert.That(options.LogLimit, Is.EqualTo(500));
            Assert.That(options.DryRun, Is.True);
            Assert.That(options.FindUselessTests, Is.True);
        }

        /// <summary>
        /// A limit must be a whole number of at least 1. The message names the launcher's option, which the user typed,
        /// since the launcher shows it.
        /// </summary>
        [TestCase("-uniMutationGuardSeconds", "0", "--guard-seconds")]
        [TestCase("-uniMutationRunSeconds", "-5", "--run-seconds")]
        [TestCase("-uniMutationLogLimit", "ten", "--log-limit")]
        [TestCase("-uniMutationGuardSeconds", "1.5", "--guard-seconds")]
        public void Parse_LimitNotPositiveWholeNumber_Throws(string name, string value, string launcherName)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(new[] { name, value }));

            Assert.That(error.Message, Is.EqualTo(launcherName + " must be a whole number of at least 1: '" + value + "'."));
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
        /// The output folder must be an absolute path, the lists of assemblies must not have empty or blank names, and a target must
        /// not be named twice.
        /// </summary>
        [TestCase("-uniMutationOutput reports/run")]
        [TestCase("-uniMutationTests A,,B")]
        [TestCase("-uniMutationTests A,\t")]
        [TestCase("-uniMutationTarget A,,B")]
        [TestCase("-uniMutationTarget A,B,A")]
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

            Assert.Throws<ArgumentException>(() => options.RequireTargets());
            Assert.Throws<ArgumentException>(() => options.RequireTests());
            Assert.Throws<ArgumentException>(() => options.RequireOutput());
        }

        /// <summary>
        /// -uniMutationSince gives the revision to mutate the changes since; without it the whole target is mutated.
        /// </summary>
        [Test]
        public void Parse_Since_IsTheRevisionOrEmpty()
        {
            Assert.That(CommandLineOptions.Parse(new[] { "-uniMutationSince", "origin/main" }).Since, Is.EqualTo("origin/main"));
            Assert.That(CommandLineOptions.Parse(new[] { "-batchmode" }).Since, Is.Empty);
        }

        /// <summary>
        /// -uniMutationTestFilter gives the regular expressions that choose the tests, split at semicolons as Unity's own
        /// -testFilter is, since a comma can be part of one. Without it there are none, and all the tests run.
        /// </summary>
        [Test]
        public void Parse_TestFilter_IsSplitAtSemicolons()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[] { "-uniMutationTestFilter", @"^Game\.\w{2,4}$;!Slow" });

            Assert.That(options.TestFilters, Is.EqualTo(new[] { @"^Game\.\w{2,4}$", "!Slow" }));
            Assert.That(CommandLineOptions.Parse(new[] { "-batchmode" }).TestFilters, Is.Empty);
        }

        /// <summary>
        /// A filter that is not a regular expression is rejected before the target is mutated, also behind the '!' that
        /// turns it around.
        /// </summary>
        [TestCase("Good;(Bad", "(Bad")]
        [TestCase("![Bad", "![Bad")]
        public void Parse_InvalidTestFilter_Throws(string value, string bad)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => CommandLineOptions.Parse(new[] { "-uniMutationTestFilter", value }));

            Assert.That(error.Message, Does.StartWith("--test-filter has an invalid regular expression '" + bad + "': "));
        }

        /// <summary>
        /// An empty filter is rejected: it would match every test and undo the others.
        /// </summary>
        [TestCase("Math;")]
        [TestCase("Math; ;Text")]
        [TestCase("!")]
        public void Parse_EmptyTestFilter_Throws(string value)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => CommandLineOptions.Parse(new[] { "-uniMutationTestFilter", value }));

            Assert.That(error.Message, Is.EqualTo("--test-filter has an empty filter: '" + value + "'."));
        }

        /// <summary>
        /// -uniMutationOnlyMissed gives the folder of the earlier report, which has to be absolute as the Editor does not run in the
        /// user's folder; without it there is none.
        /// </summary>
        [Test]
        public void Parse_OnlyMissed_IsTheFolderOrEmpty()
        {
            Assert.That(CommandLineOptions.Parse(new[] { "-uniMutationOnlyMissed", Output }).OnlyMissed, Is.EqualTo(Output));
            Assert.That(CommandLineOptions.Parse(new[] { "-batchmode" }).OnlyMissed, Is.Empty);
            ArgumentException error = Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(new[] { "-uniMutationOnlyMissed", "reports/run" }));
            Assert.That(error.Message, Is.EqualTo("--only-missed must be an absolute path: 'reports/run'."));
        }

        /// <summary>
        /// -uniMutationExclude gives the regular expression for the files that are not mutated; without it there is none.
        /// </summary>
        [Test]
        public void Parse_Exclude_IsTheExpressionOrEmpty()
        {
            Assert.That(CommandLineOptions.Parse(new[] { "-uniMutationExclude", @"/Generated/|\.g\.cs$" }).Exclude, Is.EqualTo(@"/Generated/|\.g\.cs$"));
            Assert.That(CommandLineOptions.Parse(new[] { "-batchmode" }).Exclude, Is.Empty);
        }

        /// <summary>
        /// -uniMutationExcludeCode gives the regular expression for the code that is not mutated; without it there is none, and one
        /// that is not a regular expression is rejected with the name of its own option.
        /// </summary>
        [Test]
        public void Parse_ExcludeCode_IsTheExpressionOrEmpty()
        {
            Assert.That(CommandLineOptions.Parse(new[] { "-uniMutationExcludeCode", @"^Log\." }).ExcludeCode, Is.EqualTo(@"^Log\."));
            Assert.That(CommandLineOptions.Parse(new[] { "-batchmode" }).ExcludeCode, Is.Empty);
            ArgumentException error = Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(new[] { "-uniMutationExcludeCode", "(Bad" }));
            Assert.That(error.Message, Does.StartWith("--exclude-code has an invalid regular expression '(Bad': "));
        }

        /// <summary>
        /// An expression for the files that is not a regular expression is rejected with the name of its own option.
        /// </summary>
        [Test]
        public void Parse_InvalidExclude_Throws()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(new[] { "-uniMutationExclude", "(Bad" }));

            Assert.That(error.Message, Does.StartWith("--exclude has an invalid regular expression '(Bad': "));
        }

        /// <summary>
        /// Without -uniMutationMutators a run uses the default types, which leave out Math and StringMethod.
        /// </summary>
        [Test]
        public void Parse_NoMutators_UsesTheDefaults()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[] { "-uniMutationTarget", "Game.Core" });

            Assert.That(options.Mutators, Is.EqualTo(MutatorNames.Default));
            Assert.That(options.Mutators.Count, Is.EqualTo(16));
            Assert.That(options.Mutators, Has.No.Member("Math").And.No.Member("StringMethod"));
        }

        /// <summary>
        /// -uniMutationMutators names the types to use, split at commas, in the order given.
        /// </summary>
        [Test]
        public void Parse_Mutators_AreSplitOnCommas()
        {
            CommandLineOptions options = CommandLineOptions.Parse(new[] { "-uniMutationMutators", "Math,Arithmetic" });

            Assert.That(options.Mutators, Is.EqualTo(new[] { "Math", "Arithmetic" }));
        }

        /// <summary>
        /// A type the worker does not accept is rejected with the list of the ones it does.
        /// </summary>
        [Test]
        public void Parse_UnknownMutator_Throws()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => CommandLineOptions.Parse(new[] { "-uniMutationMutators", "Arithmetic,Regex" }));

            Assert.That(error.Message, Does.Contain("Unknown mutator type 'Regex'. Supported: Arithmetic, Equality,"));
        }

        /// <summary>
        /// An empty entry, such as a doubled or trailing comma, is rejected rather than skipped.
        /// </summary>
        [TestCase("Arithmetic,,Boolean")]
        [TestCase("Arithmetic,")]
        public void Parse_EmptyMutatorEntry_Throws(string list)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => CommandLineOptions.Parse(new[] { "-uniMutationMutators", list }));

            Assert.That(error.Message, Does.Contain("--mutators has an empty name"));
        }

        /// <summary>
        /// A type named twice is rejected, since it most likely stands for another type that was meant.
        /// </summary>
        [Test]
        public void Parse_RepeatedMutator_Throws()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => CommandLineOptions.Parse(new[] { "-uniMutationMutators", "Arithmetic,Boolean,Arithmetic" }));

            Assert.That(error.Message, Does.Contain("names 'Arithmetic' more than once"));
        }
    }
}
