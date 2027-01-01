using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    public sealed class LauncherOptionsTests
    {
        /// <summary>
        /// A command line without a command is a usage error.
        /// </summary>
        [TestMethod]
        public void Parse_NoArguments_IsAUsageError()
        {
            Should.Throw<UsageException>(() => LauncherOptions.Parse(new string[0]));
        }

        /// <summary>
        /// A command the launcher does not know is a usage error.
        /// </summary>
        [TestMethod]
        public void Parse_UnknownCommand_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "start", "--project", "p" }));

            error.Message.ShouldContain("start");
        }

        /// <summary>
        /// An option that takes a value, given as the last argument, is a usage error that names the option.
        /// </summary>
        [TestMethod]
        public void Parse_OptionWithoutValue_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--project" }));

            error.Message.ShouldBe("--project needs a value");
        }

        /// <summary>
        /// An option the launcher does not know is a usage error that names the option.
        /// </summary>
        [TestMethod]
        public void Parse_UnknownOption_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--colour", "red" }));

            error.Message.ShouldBe("unknown option --colour");
        }

        /// <summary>
        /// The same when it is the last argument, where it could pass for an option that lacks its value.
        /// </summary>
        [TestMethod]
        public void Parse_UnknownOptionAtTheEnd_IsNotTakenForOneWithoutItsValue()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--project", "p", "--colour" }));

            error.Message.ShouldBe("unknown option --colour");
        }

        /// <summary>
        /// Useless tests cannot be looked for with only the changed files mutated: the tests of the other files would fail for
        /// no mutant and look useless. The order of the options does not matter.
        /// </summary>
        [TestMethod]
        [DataRow("--find-useless-tests", "--since", "main")]
        [DataRow("--since", "main", "--find-useless-tests")]
        public void Parse_FindUselessTestsWithSince_IsAUsageError(string first, string second, string third)
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", first, second, third }));

            error.Message.ShouldBe("--find-useless-tests needs the whole target, so it cannot be used with --since");
        }

        /// <summary>
        /// The mutants that an earlier run missed are a part of the target, so a search for useless tests cannot be limited to them,
        /// and neither can the changes since a revision, which may lack them. The order of the options does not matter.
        /// </summary>
        [TestMethod]
        [DataRow("--find-useless-tests --only-missed r", "--find-useless-tests needs the whole target, so it cannot be used with --only-missed")]
        [DataRow("--only-missed r --find-useless-tests", "--find-useless-tests needs the whole target, so it cannot be used with --only-missed")]
        [DataRow("--since main --only-missed r", "--only-missed cannot be used with --since")]
        [DataRow("--only-missed r --since main", "--only-missed cannot be used with --since")]
        public void Parse_OnlyMissedWithAnotherLimit_IsAUsageError(string options, string message)
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(("run " + options).Split(' ')));

            error.Message.ShouldBe(message);
        }

        /// <summary>
        /// The flags take no value and are set only when given.
        /// </summary>
        [TestMethod]
        public void Parse_Flags_AreSet()
        {
            LauncherOptions given = LauncherOptions.Parse(new[] { "run", "--prepare-only", "--reopen-editor", "--nographics", "--find-useless-tests", "--project", "p" });
            LauncherOptions absent = LauncherOptions.Parse(new[] { "run", "--project", "p" });

            given.PrepareOnly.ShouldBeTrue();
            given.ReopenEditor.ShouldBeTrue();
            given.NoGraphics.ShouldBeTrue();
            given.FindUselessTests.ShouldBeTrue();
            given.Project.ShouldBe("p");
            absent.PrepareOnly.ShouldBeFalse();
            absent.ReopenEditor.ShouldBeFalse();
            absent.NoGraphics.ShouldBeFalse();
            absent.FindUselessTests.ShouldBeFalse();
        }

        /// <summary>
        /// A watchdog limit or the process to wait for that is not a whole number is a usage error, since the watchdog
        /// could not compare it.
        /// </summary>
        [TestMethod]
        [DataRow("--stale-seconds")]
        [DataRow("--memory-limit-mb")]
        [DataRow("--startup-seconds")]
        [DataRow("--wait-for-pid")]
        public void Parse_WatchdogNumberNotWhole_IsAUsageError(string option)
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", option, "abc" }));

            error.Message.ShouldContain(option);
        }

        /// <summary>
        /// A watchdog limit below 1 is a usage error, since it would kill every Editor at its first poll.
        /// </summary>
        [TestMethod]
        [DataRow("--stale-seconds", "0")]
        [DataRow("--memory-limit-mb", "0")]
        [DataRow("--startup-seconds", "-1")]
        [DataRow("--wait-for-pid", "0")]
        public void Parse_WatchdogNumberBelowOne_IsAUsageError(string option, string value)
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", option, value }));

            error.Message.ShouldContain(option);
        }

        /// <summary>
        /// The Editor's own limits are passed on as given; the Editor checks them.
        /// </summary>
        [TestMethod]
        public void Parse_EditorNumbers_AreKeptAsGiven()
        {
            LauncherOptions options = LauncherOptions.Parse(new[] { "run", "--guard-seconds", "abc", "--run-seconds", "0", "--log-limit", "12" });

            options.GuardSeconds.ShouldBe("abc");
            options.RunSeconds.ShouldBe("0");
            options.LogLimit.ShouldBe("12");
        }

        /// <summary>
        /// The argument after an option is its value even when it starts with a dash, as in the shell entry point.
        /// </summary>
        [TestMethod]
        public void Parse_ValueStartingWithDash_IsTakenAsTheValue()
        {
            LauncherOptions options = LauncherOptions.Parse(new[] { "run", "--target", "--tests" });

            options.Target.ShouldBe("--tests");
            options.Tests.ShouldBeNull();
        }

        /// <summary>
        /// An option given twice keeps the later value.
        /// </summary>
        [TestMethod]
        public void Parse_RepeatedOption_LastWins()
        {
            LauncherOptions options = LauncherOptions.Parse(new[] { "run", "--target", "A", "--target", "B", "--stale-seconds", "5", "--stale-seconds", "9" });

            options.Target.ShouldBe("B");
            options.StaleSeconds.ShouldBe(9);
        }

        /// <summary>
        /// Without the options the watchdog uses its defaults, the Editor's options stay unset, and every command is read.
        /// </summary>
        [TestMethod]
        public void Parse_Defaults()
        {
            LauncherOptions options = LauncherOptions.Parse(new[] { "check" });

            options.Command.ShouldBe("check");
            options.StaleSeconds.ShouldBe(45);
            options.MemoryLimitMb.ShouldBe(8192);
            options.StartupSeconds.ShouldBe(600);
            options.WaitForPid.ShouldBeNull();
            options.Unity.ShouldBeNull();
            options.Output.ShouldBeNull();
            options.GuardSeconds.ShouldBeNull();
            foreach (string command in new[] { "run", "resume", "dry-run", "check", "restore" })
            {
                LauncherOptions.Parse(new[] { command }).Command.ShouldBe(command);
            }
        }

        /// <summary>
        /// The mutator list is kept as given; the Editor checks the names, since it knows which types there are.
        /// </summary>
        [TestMethod]
        public void Parse_Mutators_AreKeptAsGiven()
        {
            LauncherOptions options = LauncherOptions.Parse(new[] { "check", "--mutators", "Math,,NoSuch" });

            options.Mutators.ShouldBe("Math,,NoSuch");
        }

        /// <summary>
        /// An empty mutator list, such as an unset shell variable, is a usage error rather than a run with the defaults.
        /// </summary>
        [TestMethod]
        public void Parse_EmptyMutators_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--mutators", "" }));

            error.Message.ShouldContain("--mutators");
        }

        /// <summary>
        /// An empty report folder, such as an unset shell variable, is a usage error rather than a run on the whole target.
        /// </summary>
        [TestMethod]
        public void Parse_EmptyOnlyMissed_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--only-missed", "" }));

            error.Message.ShouldBe("--only-missed needs the output folder of an earlier run");
        }

        /// <summary>
        /// An empty revision, such as an unset shell variable, is a usage error rather than a run on the whole target.
        /// </summary>
        [TestMethod]
        public void Parse_EmptySince_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--since", "" }));

            error.Message.ShouldBe("--since needs a git revision");
        }

        /// <summary>
        /// An empty test filter, such as an unset shell variable, is a usage error rather than a run with all the tests.
        /// </summary>
        [TestMethod]
        public void Parse_EmptyTestFilter_IsAUsageError()
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", "--test-filter", "" }));

            error.Message.ShouldBe("--test-filter needs a regular expression");
        }

        /// <summary>
        /// An empty expression for the files to leave out, such as an unset shell variable, is a usage error: it would match
        /// every file.
        /// </summary>
        [TestMethod]
        [DataRow("--exclude")]
        [DataRow("--exclude-code")]
        public void Parse_EmptyExclude_IsAUsageError(string option)
        {
            UsageException error = Should.Throw<UsageException>(() => LauncherOptions.Parse(new[] { "run", option, "" }));

            error.Message.ShouldBe(option + " needs a regular expression");
        }
    }
}
