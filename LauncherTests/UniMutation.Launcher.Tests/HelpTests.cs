using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests
{
    /// <summary>
    /// The help of the entry scripts, which they show without a Unity to build the launcher with.
    /// </summary>
    [TestClass]
    public sealed class HelpTests
    {
        /// <summary>
        /// Asking for help is no error, wherever the option is, and shows the version and the whole text.
        /// </summary>
        [TestMethod]
        [DataRow("--help")]
        [DataRow("-h")]
        [DataRow("help")]
        [DataRow("run", "--target", "T", "--help")]
        public void Help_ShowsTheVersionAndTheOptions(params string[] args)
        {
            (int code, string output, string errors) = EntryScriptRun.Run(args, new Dictionary<string, string>());

            code.ShouldBe(0, errors);
            errors.ShouldBeEmpty();
            output.ReplaceLineEndings("\n").Trim().ShouldBe("UniMutation " + Version() + "\n\n" + HelpText().Trim());
        }

        /// <summary>
        /// Without a project the scripts cannot go on. They say so, name their version, and tell how to get help.
        /// </summary>
        [TestMethod]
        [DataRow]
        [DataRow("run", "--target", "T")]
        public void MissingProject_IsAUsageErrorThatNamesTheHelp(params string[] args)
        {
            (int code, string output, string errors) = EntryScriptRun.Run(args, new Dictionary<string, string>());

            code.ShouldBe(64);
            output.ShouldBeEmpty();
            errors.ShouldContain("UniMutation " + Version());
            errors.ShouldContain("--help");
        }

        /// <summary>
        /// The help explains exactly the options that the usage lists, each on a line of its own, and --help.
        /// </summary>
        [TestMethod]
        public void HelpText_ExplainsTheOptionsOfTheUsage()
        {
            List<string> explained = Regex.Matches(HelpText(), @"^  (--[a-z-]+)", RegexOptions.Multiline)
                .Select(match => match.Groups[1].Value)
                .ToList();

            List<string> listed = Regex.Matches(Usage.Text, @"--[a-z-]+").Select(match => match.Value).Distinct().Append("--help").ToList();
            explained.ShouldBe(listed, ignoreOrder: true);
        }

        private static string HelpText()
        {
            return File.ReadAllText(Path.Combine(EntryScriptRun.Tools, "help.txt")).ReplaceLineEndings("\n");
        }

        private static string Version()
        {
            return new PackageInUse(Path.Combine(RepoPaths.Root(), "Packages", "src")).Version;
        }
    }
}
