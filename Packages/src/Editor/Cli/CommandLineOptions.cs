using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Cli
{
    /// <summary>
    /// UniMutation's options, read from the Editor's command line among Unity's own arguments.
    /// </summary>
    internal sealed class CommandLineOptions
    {
        public const int DefaultGuardSeconds = 2;
        public const int DefaultRunSeconds = 20;
        public const int DefaultLogLimit = 10000;

        private const string Prefix = "-uniMutation";
        private const string TargetName = "-uniMutationTarget";
        private const string TestsName = "-uniMutationTests";
        private const string OutputName = "-uniMutationOutput";
        private const string GuardSecondsName = "-uniMutationGuardSeconds";
        private const string RunSecondsName = "-uniMutationRunSeconds";
        private const string LogLimitName = "-uniMutationLogLimit";
        private const string DryRunName = "-uniMutationDryRun";
        private const string MutatorsName = "-uniMutationMutators";
        private const string SinceName = "-uniMutationSince";
        private const string OnlyMissedName = "-uniMutationOnlyMissed";
        private const string ExcludeName = "-uniMutationExclude";
        private const string ExcludeCodeName = "-uniMutationExcludeCode";
        private const string TestFilterName = "-uniMutationTestFilter";
        private const string FindUselessTestsName = "-uniMutationFindUselessTests";

        private readonly IReadOnlyList<string> targets;
        private readonly IReadOnlyList<string> tests;
        private readonly string output;

        private CommandLineOptions(
            IReadOnlyList<string> targets, IReadOnlyList<string> tests, string output, int guardSeconds, int runSeconds, int logLimit, bool dryRun,
            IReadOnlyList<string> mutators, string since, string onlyMissed, string exclude, string excludeCode, IReadOnlyList<string> testFilters,
            bool findUselessTests)
        {
            this.targets = targets;
            this.tests = tests;
            this.output = output;
            GuardSeconds = guardSeconds;
            RunSeconds = runSeconds;
            LogLimit = logLimit;
            DryRun = dryRun;
            Mutators = mutators;
            Since = since;
            OnlyMissed = onlyMissed;
            Exclude = exclude;
            ExcludeCode = excludeCode;
            TestFilters = testFilters;
            FindUselessTests = findUselessTests;
        }

        /// <summary>Seconds a mutant may loop or recurse in one test before its guard stops it.</summary>
        public int GuardSeconds { get; }

        /// <summary>Seconds one mutant's whole test run may take.</summary>
        public int RunSeconds { get; }

        /// <summary>Log messages one mutant's run may write before it counts as a log flood.</summary>
        public int LogLimit { get; }

        /// <summary>True when only the mutants are listed, without changing the project or running tests.</summary>
        public bool DryRun { get; }

        /// <summary>The mutator types to use, by their Stryker names: the given ones, or the defaults.</summary>
        public IReadOnlyList<string> Mutators { get; }

        /// <summary>The git revision to mutate only the changes since, or "" to mutate the whole target.</summary>
        public string Since { get; }

        /// <summary>
        /// The absolute path of an earlier run's report folder, to run only the mutants that no test detected there, or "" to run
        /// all.
        /// </summary>
        public string OnlyMissed { get; }

        /// <summary>
        /// The regular expression for the files of the target that are not mutated, looked for in their path in the project,
        /// or "" to leave none out.
        /// </summary>
        public string Exclude { get; }

        /// <summary>
        /// The regular expression for the code that is not mutated, looked for in each statement, or "" to leave none out.
        /// </summary>
        public string ExcludeCode { get; }

        /// <summary>
        /// The regular expressions that choose the tests by their full name, each with a '!' before it to leave the matches
        /// out instead, or none to run all the tests of the test assemblies.
        /// </summary>
        public IReadOnlyList<string> TestFilters { get; }

        /// <summary>True when the run only looks for tests that never fail, which takes far fewer mutants.</summary>
        public bool FindUselessTests { get; }

        /// <summary>
        /// Reads UniMutation's options from <paramref name="args"/>, the Editor's whole command line. Arguments that do
        /// not start with "-uniMutation" belong to Unity and are skipped.
        /// </summary>
        /// <exception cref="ArgumentException">An option is unknown, repeated, missing its value, or has a bad value.</exception>
        public static CommandLineOptions Parse(string[] args)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> flags = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < args.Length; index++)
            {
                string name = args[index];
                if (!name.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                if (name == DryRunName || name == FindUselessTestsName)
                {
                    RejectRepeated(!flags.Add(name), name);
                    continue;
                }

                if (!IsValueOption(name))
                {
                    throw new ArgumentException("Unknown option " + LauncherName(name) + ".");
                }

                RejectRepeated(values.ContainsKey(name), name);
                // A value never starts with '-' unless it is a negative number, so a following option is not swallowed when the
                // value is forgotten, and a negative number is still rejected as a number rather than as a missing value.
                if (index + 1 >= args.Length || LooksLikeOption(args[index + 1]))
                {
                    throw new ArgumentException(LauncherName(name) + " needs a value.");
                }

                index++;
                values[name] = args[index];
            }

            return new CommandLineOptions(
                values.TryGetValue(TargetName, out string targetList) ? SplitTargets(targetList) : Array.Empty<string>(),
                values.TryGetValue(TestsName, out string testList) ? SplitNames(TestsName, testList) : Array.Empty<string>(),
                values.TryGetValue(OutputName, out string outputPath) ? AbsolutePath(OutputName, outputPath) : "",
                PositiveOrDefault(values, GuardSecondsName, DefaultGuardSeconds),
                PositiveOrDefault(values, RunSecondsName, DefaultRunSeconds),
                PositiveOrDefault(values, LogLimitName, DefaultLogLimit),
                flags.Contains(DryRunName),
                values.TryGetValue(MutatorsName, out string mutatorList) ? SplitMutators(mutatorList) : MutatorNames.Default,
                ValueOrEmpty(values, SinceName),
                values.TryGetValue(OnlyMissedName, out string earlierReport) ? AbsolutePath(OnlyMissedName, earlierReport) : "",
                values.TryGetValue(ExcludeName, out string exclude) ? RequireRegex(ExcludeName, exclude, exclude) : "",
                values.TryGetValue(ExcludeCodeName, out string excludeCode) ? RequireRegex(ExcludeCodeName, excludeCode, excludeCode) : "",
                values.TryGetValue(TestFilterName, out string filterList) ? SplitTestFilters(filterList) : Array.Empty<string>(),
                flags.Contains(FindUselessTestsName));
        }

        /// <summary>The names of the assemblies to mutate, each once.</summary>
        /// <exception cref="ArgumentException">-uniMutationTarget was not given.</exception>
        public IReadOnlyList<string> RequireTargets()
        {
            return RequireNames(targets, TargetName);
        }

        /// <summary>The names of the test assemblies that test the targets.</summary>
        /// <exception cref="ArgumentException">-uniMutationTests was not given.</exception>
        public IReadOnlyList<string> RequireTests()
        {
            return RequireNames(tests, TestsName);
        }

        /// <summary>The absolute path of the folder the reports go to.</summary>
        /// <exception cref="ArgumentException">-uniMutationOutput was not given.</exception>
        public string RequireOutput()
        {
            return Require(output, OutputName);
        }

        private static bool IsValueOption(string name)
        {
            return name == TargetName || name == TestsName || name == OutputName || name == GuardSecondsName
                   || name == RunSecondsName || name == LogLimitName || name == MutatorsName || name == SinceName
                   || name == OnlyMissedName || name == ExcludeName || name == ExcludeCodeName || name == TestFilterName;
        }

        private static void RejectRepeated(bool alreadyGiven, string name)
        {
            if (alreadyGiven)
            {
                throw new ArgumentException(LauncherName(name) + " is given more than once.");
            }
        }

        private static string ValueOrEmpty(Dictionary<string, string> values, string name)
        {
            return values.TryGetValue(name, out string value) ? value : "";
        }

        private static IReadOnlyList<string> SplitNames(string option, string list)
        {
            string[] names = list.Split(',').Select(name => name.Trim()).ToArray();
            if (names.Any(name => name.Length == 0))
            {
                throw new ArgumentException(LauncherName(option) + " has an empty name: '" + list + "'.");
            }

            return names;
        }

        private static IReadOnlyList<string> SplitTargets(string list)
        {
            IReadOnlyList<string> names = SplitNames(TargetName, list);
            RejectRepeatedName(TargetName, names, list);
            return names;
        }

        private static IReadOnlyList<string> SplitMutators(string list)
        {
            IReadOnlyList<string> names = SplitNames(MutatorsName, list);
            string unknown = names.FirstOrDefault(name => !MutatorNames.All.Contains(name));
            if (unknown != null)
            {
                throw new ArgumentException(
                    "Unknown mutator type '" + unknown + "'. Supported: " + string.Join(", ", MutatorNames.All) + ".");
            }

            RejectRepeatedName(MutatorsName, names, list);
            return names;
        }

        // A name given twice is most likely a typo for another one, which would then be left out without a word.
        private static void RejectRepeatedName(string option, IReadOnlyList<string> names, string list)
        {
            string repeated = names.GroupBy(name => name).Where(group => group.Count() > 1).Select(group => group.Key).FirstOrDefault();
            if (repeated != null)
            {
                throw new ArgumentException(LauncherName(option) + " names '" + repeated + "' more than once: '" + list + "'.");
            }
        }

        // The same form as Unity's own -testFilter. The Test Framework would only meet a bad expression when the tests
        // start, after the target has been mutated and compiled.
        private static IReadOnlyList<string> SplitTestFilters(string list)
        {
            string[] filters = list.Split(';');
            foreach (string filter in filters)
            {
                string expression = filter.StartsWith("!", StringComparison.Ordinal) ? filter.Substring(1) : filter;
                if (expression.Trim().Length == 0)
                {
                    throw new ArgumentException(LauncherName(TestFilterName) + " has an empty filter: '" + list + "'.");
                }

                RequireRegex(TestFilterName, expression, filter);
            }

            return filters;
        }

        // Returns the expression, which is the given value or a part of it.
        private static string RequireRegex(string name, string expression, string given)
        {
            try
            {
                _ = new Regex(expression);
                return expression;
            }
            catch (ArgumentException exception)
            {
                throw new ArgumentException(
                    LauncherName(name) + " has an invalid regular expression '" + given + "': " + exception.Message, exception);
            }
        }

        private static bool LooksLikeOption(string arg)
        {
            return arg.StartsWith("-", StringComparison.Ordinal) && !(arg.Length > 1 && char.IsDigit(arg[1]));
        }

        // The launcher's name for an Editor option, such as --guard-seconds for -uniMutationGuardSeconds. The messages
        // reach the user through the launcher, and the user typed the launcher's names.
        private static string LauncherName(string editorName)
        {
            if (!editorName.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return editorName;
            }

            StringBuilder name = new StringBuilder("-");
            foreach (char character in editorName.Substring(Prefix.Length))
            {
                if (char.IsUpper(character))
                {
                    name.Append('-').Append(char.ToLowerInvariant(character));
                }
                else
                {
                    name.Append(character);
                }
            }

            return name.ToString();
        }

        private static string AbsolutePath(string name, string path)
        {
            if (!Path.IsPathRooted(path))
            {
                throw new ArgumentException(LauncherName(name) + " must be an absolute path: '" + path + "'.");
            }

            return path;
        }

        private static int PositiveOrDefault(Dictionary<string, string> values, string name, int defaultValue)
        {
            if (!values.TryGetValue(name, out string text))
            {
                return defaultValue;
            }

            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < 1)
            {
                throw new ArgumentException(LauncherName(name) + " must be a whole number of at least 1: '" + text + "'.");
            }

            return value;
        }

        private static IReadOnlyList<string> RequireNames(IReadOnlyList<string> names, string option)
        {
            if (names.Count == 0)
            {
                throw new ArgumentException(LauncherName(option) + " is required.");
            }

            return names;
        }

        private static string Require(string value, string name)
        {
            if (value.Length == 0)
            {
                throw new ArgumentException(LauncherName(name) + " is required.");
            }

            return value;
        }
    }
}
