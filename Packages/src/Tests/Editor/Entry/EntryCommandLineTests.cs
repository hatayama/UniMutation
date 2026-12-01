using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Entry;
using UnityEngine;

namespace UniMutation.Editor.Tests.Entry
{
    public class EntryCommandLineTests
    {
        // Windows refuses < and > in a path, so the made-up folder has neither.
        private const string ToolsDirectory = "TOOLS_DIR";

        /// <summary>
        /// On macOS the Editor's application path is the app bundle, so the binary the entry script needs is inside it.
        /// </summary>
        [Test]
        public void UnityBinary_Mac_PointsIntoTheBundle()
        {
            string binary = EntryCommandLine.UnityBinary(RuntimePlatform.OSXEditor, "<UNITY_ROOT>/Unity.app");

            Assert.That(binary, Is.EqualTo("<UNITY_ROOT>/Unity.app/Contents/MacOS/Unity"));
        }

        /// <summary>
        /// On Windows and Linux the Editor's application path is already the binary.
        /// </summary>
        [TestCase(RuntimePlatform.WindowsEditor, "<UNITY_ROOT>/Editor/Unity.exe")]
        [TestCase(RuntimePlatform.LinuxEditor, "<UNITY_ROOT>/Editor/Unity")]
        public void UnityBinary_WindowsAndLinux_IsTheApplicationPath(RuntimePlatform platform, string applicationPath)
        {
            Assert.That(EntryCommandLine.UnityBinary(platform, applicationPath), Is.EqualTo(applicationPath));
        }

        /// <summary>
        /// Windows has no POSIX shell, so the command runs uni-mutation.ps1 with Windows PowerShell.
        /// </summary>
        [Test]
        public void Format_Windows_UsesPowerShell()
        {
            string line = EntryCommandLine.Format(RuntimePlatform.WindowsEditor, ToolsDirectory, "restore", "<UNITY>", "<PROJECT_ROOT>");

            Assert.That(line, Is.EqualTo("powershell -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(ToolsDirectory, "uni-mutation.ps1")
                + "\" restore --unity \"<UNITY>\" --project \"<PROJECT_ROOT>\""));
        }

        /// <summary>
        /// macOS and Linux run uni-mutation.sh with sh.
        /// </summary>
        [TestCase(RuntimePlatform.OSXEditor)]
        [TestCase(RuntimePlatform.LinuxEditor)]
        public void Format_MacAndLinux_UsesSh(RuntimePlatform platform)
        {
            string line = EntryCommandLine.Format(platform, ToolsDirectory, "resume", "<UNITY>", "<PROJECT_ROOT>");

            Assert.That(line, Is.EqualTo("sh \"" + Path.Combine(ToolsDirectory, "uni-mutation.sh")
                + "\" resume --unity \"<UNITY>\" --project \"<PROJECT_ROOT>\""));
        }
    }
}
