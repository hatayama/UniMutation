using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Entry;
using UnityEngine;

namespace UniMutation.Editor.Tests.Entry
{
    public class LauncherProcessTests
    {
        // Windows refuses < and > in a path, so the made-up folder has neither.
        private const string ToolsDirectory = "TOOLS_DIR";

        /// <summary>
        /// On Windows each argument is put in double quotes, so a path with spaces stays one argument.
        /// </summary>
        [Test]
        public void Arguments_Windows_DoubleQuotes()
        {
            string line = LauncherProcess.Arguments(RuntimePlatform.WindowsEditor, new[] { "run", "<PROJECT ROOT>" });

            Assert.That(line, Is.EqualTo("\"run\" \"<PROJECT ROOT>\""));
        }

        /// <summary>
        /// A backslash before the closing quote would escape it on Windows, so trailing backslashes are doubled.
        /// </summary>
        [Test]
        public void Arguments_Windows_DoublesTrailingBackslashes()
        {
            string line = LauncherProcess.Arguments(RuntimePlatform.WindowsEditor, new[] { "<OUTPUT_DIR>\\", "<PROJECT_ROOT>" });

            Assert.That(line, Is.EqualTo("\"<OUTPUT_DIR>\\\\\" \"<PROJECT_ROOT>\""));
        }

        /// <summary>
        /// A double quote cannot be passed whole on Windows, so it is refused instead of splitting the argument.
        /// </summary>
        [Test]
        public void Arguments_Windows_RejectsADoubleQuote()
        {
            Assert.Throws<ArgumentException>(() => LauncherProcess.Arguments(RuntimePlatform.WindowsEditor, new[] { "a\"b" }));
        }

        /// <summary>
        /// On macOS and Linux each argument is put in single quotes, with a single quote inside written as '\''.
        /// </summary>
        [TestCase(RuntimePlatform.OSXEditor)]
        [TestCase(RuntimePlatform.LinuxEditor)]
        public void Arguments_Unix_SingleQuotesAndEscapes(RuntimePlatform platform)
        {
            string line = LauncherProcess.Arguments(platform, new[] { "it's", "<PROJECT ROOT>" });

            Assert.That(line, Is.EqualTo("'it'\\''s' '<PROJECT ROOT>'"));
        }

        /// <summary>
        /// Windows runs uni-mutation.ps1 with Windows PowerShell, which needs the execution policy bypassed.
        /// </summary>
        [Test]
        public void Command_Windows_UsesPowerShell()
        {
            (string fileName, IReadOnlyList<string> arguments) = LauncherProcess.Command(RuntimePlatform.WindowsEditor, ToolsDirectory, new[] { "check" });

            Assert.That(fileName, Is.EqualTo("powershell.exe"));
            Assert.That(arguments, Is.EqualTo(new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(ToolsDirectory, "uni-mutation.ps1"), "check" }));
        }

        /// <summary>
        /// macOS and Linux run uni-mutation.sh with sh.
        /// </summary>
        [Test]
        public void Command_Unix_UsesSh()
        {
            (string fileName, IReadOnlyList<string> arguments) = LauncherProcess.Command(RuntimePlatform.LinuxEditor, ToolsDirectory, new[] { "check" });

            Assert.That(fileName, Is.EqualTo("/bin/sh"));
            Assert.That(arguments, Is.EqualTo(new[] { Path.Combine(ToolsDirectory, "uni-mutation.sh"), "check" }));
        }

        /// <summary>
        /// On macOS and Linux the run is started through nohup in the background with its output in a log, so it keeps
        /// running and writing after the Editor that started it has closed.
        /// </summary>
        [TestCase(RuntimePlatform.OSXEditor)]
        [TestCase(RuntimePlatform.LinuxEditor)]
        public void DetachedCommand_Unix_RunsInTheBackgroundWithALog(RuntimePlatform platform)
        {
            (string fileName, IReadOnlyList<string> arguments) = LauncherProcess.DetachedCommand(platform, ToolsDirectory, new[] { "run" });

            Assert.That(fileName, Is.EqualTo("/bin/sh"));
            Assert.That(arguments, Is.EqualTo(new[]
            {
                "-c", "nohup /bin/sh \"$0\" \"$@\" > \"$UNIMUTATION_WINDOW_LOG\" 2>&1 < /dev/null &", Path.Combine(ToolsDirectory, "uni-mutation.sh"), "run",
            }));
        }

        /// <summary>
        /// On Windows the detached run is the same command as the check: the launcher outlives the Editor there.
        /// </summary>
        [Test]
        public void DetachedCommand_Windows_IsTheCommand()
        {
            (string fileName, IReadOnlyList<string> arguments) = LauncherProcess.DetachedCommand(RuntimePlatform.WindowsEditor, ToolsDirectory, new[] { "run" });

            Assert.That(fileName, Is.EqualTo("powershell.exe"));
            Assert.That(arguments, Is.EqualTo(new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(ToolsDirectory, "uni-mutation.ps1"), "run" }));
        }
    }
}
