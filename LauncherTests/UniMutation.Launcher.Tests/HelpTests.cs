using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
        private static readonly string Tools = Path.Combine(RepoPaths.Root(), "Packages", "src", "Tools~");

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
            (int code, string output, string errors) = RunScript(args);

            code.ShouldBe(0, errors);
            errors.ShouldBeEmpty();
            output.ReplaceLineEndings("\n").Trim().ShouldBe("UniMutation " + Version() + "\n\n" + HelpText().Trim());
        }

        /// <summary>
        /// Without a Unity and a project the scripts cannot go on. They say so, which version they are, and how to get help.
        /// </summary>
        [TestMethod]
        [DataRow]
        [DataRow("run", "--target", "T")]
        public void MissingProject_IsAUsageErrorThatNamesTheHelp(params string[] args)
        {
            (int code, string output, string errors) = RunScript(args);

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
            return File.ReadAllText(Path.Combine(Tools, "help.txt")).ReplaceLineEndings("\n");
        }

        private static string Version()
        {
            return new PackageInUse(Path.Combine(RepoPaths.Root(), "Packages", "src")).Version;
        }

        private static (int Code, string Output, string Errors) RunScript(string[] args)
        {
            bool windows = OperatingSystem.IsWindows();
            string[] script = windows
                ? new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(Tools, "uni-mutation.ps1") }
                : new[] { Path.Combine(Tools, "uni-mutation.sh") };
            ProcessStartInfo startInfo = new ProcessStartInfo(windows ? "powershell.exe" : "/bin/sh")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in script.Concat(args))
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(startInfo)!;
            // Both at once, so that neither pipe fills up while the other is read.
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output.Result, errors);
        }
    }
}
