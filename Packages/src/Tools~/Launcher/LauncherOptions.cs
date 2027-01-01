using System;
using System.Collections.Generic;
using System.Globalization;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The launcher's command and options as given on the command line.
    /// </summary>
    internal sealed class LauncherOptions
    {
        public string Command { get; private set; } = "";

        public string? Unity { get; private set; }

        public string? Project { get; private set; }

        public string? Target { get; private set; }

        public string? Tests { get; private set; }

        public string? Output { get; private set; }

        public string? GuardSeconds { get; private set; }

        public string? RunSeconds { get; private set; }

        public string? LogLimit { get; private set; }

        public string? Mutators { get; private set; }

        public string? Since { get; private set; }

        public string? OnlyMissed { get; private set; }

        public string? Exclude { get; private set; }

        public string? ExcludeCode { get; private set; }

        public string? TestFilter { get; private set; }

        public int StaleSeconds { get; private set; } = 45;

        public int MemoryLimitMb { get; private set; } = 8192;

        public int StartupSeconds { get; private set; } = 600;

        public int? WaitForPid { get; private set; }

        public bool PrepareOnly { get; private set; }

        public bool ReopenEditor { get; private set; }

        public bool NoGraphics { get; private set; }

        public bool FindUselessTests { get; private set; }

        /// <summary>
        /// Reads the command and its options. Throws a UsageException for a missing or unknown command, an unknown
        /// option, an option without its value, a watchdog limit that is not a whole number of at least 1, or options that
        /// exclude each other.
        /// </summary>
        public static LauncherOptions Parse(IReadOnlyList<string> args)
        {
            if (args.Count == 0)
            {
                throw new UsageException("no command given");
            }

            if (Array.IndexOf(Commands, args[0]) < 0)
            {
                throw new UsageException("unknown command " + args[0]);
            }

            LauncherOptions options = new LauncherOptions { Command = args[0] };
            for (int i = 1; i < args.Count; i++)
            {
                string option = args[i];
                if (options.SetFlag(option))
                {
                    continue;
                }

                if (Array.IndexOf(ValueOptions, option) < 0)
                {
                    throw new UsageException("unknown option " + option);
                }

                if (i + 1 >= args.Count)
                {
                    throw new UsageException(option + " needs a value");
                }

                // As in the shell entry point, the next argument is the value even when it starts with a dash.
                options.SetValue(option, args[i + 1]);
                i++;
            }

            // With a part of the target mutated, a test of the other part fails for no mutant and would look useless.
            if (options.FindUselessTests && options.Since != null)
            {
                throw new UsageException("--find-useless-tests needs the whole target, so it cannot be used with --since");
            }

            if (options.FindUselessTests && options.OnlyMissed != null)
            {
                throw new UsageException("--find-useless-tests needs the whole target, so it cannot be used with --only-missed");
            }

            // Every missed mutant in a file that did not change would count as not found.
            if (options.Since != null && options.OnlyMissed != null)
            {
                throw new UsageException("--only-missed cannot be used with --since");
            }

            return options;
        }

        /// <summary>
        /// The project folder that the arguments name, also when they cannot be parsed, or null when they name none.
        /// </summary>
        public static string? ProjectIn(IReadOnlyList<string> args)
        {
            for (int i = 1; i < args.Count - 1; i++)
            {
                if (args[i] == "--project")
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private static readonly string[] Commands = { "run", "resume", "dry-run", "check", "restore" };

        // Those that SetValue reads.
        private static readonly string[] ValueOptions =
        {
            "--unity", "--project", "--target", "--tests", "--output", "--guard-seconds", "--run-seconds", "--log-limit", "--mutators",
            "--since", "--only-missed", "--exclude", "--exclude-code", "--test-filter", "--stale-seconds", "--memory-limit-mb",
            "--startup-seconds", "--wait-for-pid",
        };

        private bool SetFlag(string option)
        {
            switch (option)
            {
                case "--prepare-only":
                    PrepareOnly = true;
                    return true;
                case "--reopen-editor":
                    ReopenEditor = true;
                    return true;
                case "--nographics":
                    NoGraphics = true;
                    return true;
                case "--find-useless-tests":
                    FindUselessTests = true;
                    return true;
                default:
                    return false;
            }
        }

        private void SetValue(string option, string value)
        {
            switch (option)
            {
                case "--unity":
                    Unity = value;
                    break;
                case "--project":
                    Project = value;
                    break;
                case "--target":
                    Target = value;
                    break;
                case "--tests":
                    Tests = value;
                    break;
                case "--output":
                    Output = value;
                    break;
                // The Editor checks its own limits and exits with 4 on a bad one, so they are passed on as given.
                case "--guard-seconds":
                    GuardSeconds = value;
                    break;
                case "--run-seconds":
                    RunSeconds = value;
                    break;
                case "--log-limit":
                    LogLimit = value;
                    break;
                // The Editor checks the names, since it knows which mutator types there are. An empty list is refused here:
                // the commands pass on only a value that is there, so it would run with the defaults without a word.
                case "--mutators":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--mutators needs at least one mutator type");
                    }

                    Mutators = value;
                    break;
                // Git checks the revision once the Editor prepares the run. An empty one is refused here for the same reason as
                // an empty mutator list: the whole target would be mutated without a word.
                case "--since":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--since needs a git revision");
                    }

                    Since = value;
                    break;
                case "--only-missed":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--only-missed needs the output folder of an earlier run");
                    }

                    OnlyMissed = value;
                    break;
                // The Editor checks the expressions, as they are for its own regular expression engine.
                case "--exclude":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--exclude needs a regular expression");
                    }

                    Exclude = value;
                    break;
                case "--exclude-code":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--exclude-code needs a regular expression");
                    }

                    ExcludeCode = value;
                    break;
                case "--test-filter":
                    if (value.Length == 0)
                    {
                        throw new UsageException("--test-filter needs a regular expression");
                    }

                    TestFilter = value;
                    break;
                case "--stale-seconds":
                    StaleSeconds = PositiveWhole(option, value);
                    break;
                case "--memory-limit-mb":
                    MemoryLimitMb = PositiveWhole(option, value);
                    break;
                case "--startup-seconds":
                    StartupSeconds = PositiveWhole(option, value);
                    break;
                case "--wait-for-pid":
                    WaitForPid = PositiveWhole(option, value);
                    break;
                default:
                    throw new InvalidOperationException("the option " + option + " is listed but not read");
            }
        }

        private static int PositiveWhole(string option, string value)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1)
            {
                throw new UsageException(option + " needs a whole number of at least 1, not '" + value + "'");
            }

            return number;
        }
    }
}
