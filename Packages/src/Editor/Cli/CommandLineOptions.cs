using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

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

        private readonly string target;
        private readonly IReadOnlyList<string> tests;
        private readonly string output;

        private CommandLineOptions(
            string target, IReadOnlyList<string> tests, string output, int guardSeconds, int runSeconds, int logLimit, bool dryRun)
        {
            this.target = target;
            this.tests = tests;
            this.output = output;
            GuardSeconds = guardSeconds;
            RunSeconds = runSeconds;
            LogLimit = logLimit;
            DryRun = dryRun;
        }

        /// <summary>Seconds a mutant may loop or recurse in one test before its guard stops it.</summary>
        public int GuardSeconds { get; }

        /// <summary>Seconds one mutant's whole test run may take.</summary>
        public int RunSeconds { get; }

        /// <summary>Log messages one mutant's run may write before it counts as a log flood.</summary>
        public int LogLimit { get; }

        /// <summary>True when only the mutants are listed, without changing the project or running tests.</summary>
        public bool DryRun { get; }

        /// <summary>
        /// Reads UniMutation's options from <paramref name="args"/>, the Editor's whole command line. Arguments that do
        /// not start with "-uniMutation" belong to Unity and are skipped.
        /// </summary>
        /// <exception cref="ArgumentException">An option is unknown, repeated, missing its value, or has a bad value.</exception>
        public static CommandLineOptions Parse(string[] args)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            bool dryRun = false;
            for (int index = 0; index < args.Length; index++)
            {
                string name = args[index];
                if (!name.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                if (name == DryRunName)
                {
                    RejectRepeated(dryRun, name);
                    dryRun = true;
                    continue;
                }

                if (!IsValueOption(name))
                {
                    throw new ArgumentException("Unknown option " + name + ".");
                }

                RejectRepeated(values.ContainsKey(name), name);
                // A value never starts with '-', so a following option is not swallowed when the value is forgotten.
                if (index + 1 >= args.Length || args[index + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    throw new ArgumentException(name + " needs a value.");
                }

                index++;
                values[name] = args[index];
            }

            return new CommandLineOptions(
                ValueOrEmpty(values, TargetName),
                values.TryGetValue(TestsName, out string testList) ? SplitNames(testList) : Array.Empty<string>(),
                values.TryGetValue(OutputName, out string outputPath) ? AbsolutePath(outputPath) : "",
                PositiveOrDefault(values, GuardSecondsName, DefaultGuardSeconds),
                PositiveOrDefault(values, RunSecondsName, DefaultRunSeconds),
                PositiveOrDefault(values, LogLimitName, DefaultLogLimit),
                dryRun);
        }

        /// <summary>The name of the assembly to mutate.</summary>
        /// <exception cref="ArgumentException">-uniMutationTarget was not given.</exception>
        public string RequireTarget()
        {
            return Require(target, TargetName);
        }

        /// <summary>The names of the test assemblies that test the target.</summary>
        /// <exception cref="ArgumentException">-uniMutationTests was not given.</exception>
        public IReadOnlyList<string> RequireTests()
        {
            if (tests.Count == 0)
            {
                throw new ArgumentException(TestsName + " is required.");
            }

            return tests;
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
                   || name == RunSecondsName || name == LogLimitName;
        }

        private static void RejectRepeated(bool alreadyGiven, string name)
        {
            if (alreadyGiven)
            {
                throw new ArgumentException(name + " is given more than once.");
            }
        }

        private static string ValueOrEmpty(Dictionary<string, string> values, string name)
        {
            return values.TryGetValue(name, out string value) ? value : "";
        }

        private static IReadOnlyList<string> SplitNames(string list)
        {
            string[] names = list.Split(',').Select(name => name.Trim()).ToArray();
            if (names.Any(name => name.Length == 0))
            {
                throw new ArgumentException(TestsName + " has an empty name: '" + list + "'.");
            }

            return names;
        }

        private static string AbsolutePath(string path)
        {
            if (!Path.IsPathRooted(path))
            {
                throw new ArgumentException(OutputName + " must be an absolute path: '" + path + "'.");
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
                throw new ArgumentException(name + " must be a whole number of at least 1: '" + text + "'.");
            }

            return value;
        }

        private static string Require(string value, string name)
        {
            if (value.Length == 0)
            {
                throw new ArgumentException(name + " is required.");
            }

            return value;
        }
    }
}
