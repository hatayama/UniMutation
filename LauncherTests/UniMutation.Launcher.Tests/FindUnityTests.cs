using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests
{
    /// <summary>
    /// How the entry scripts find the Unity of the project when --unity does not name one. The Unity here is an empty file, so a
    /// script that has found it ends with 3, because there is no compiler next to it, and names the folder.
    /// </summary>
    [TestClass]
    public sealed class FindUnityTests
    {
        // No Unity has this version, so the tests never find one that is installed on the computer.
        private const string UnityVersion = "2022.3.999f9";

        private string root = "";
        private string project = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-find-unity-" + Guid.NewGuid().ToString("N"));
            project = Path.Combine(root, "project");
            Directory.CreateDirectory(Path.Combine(project, "ProjectSettings"));
            File.WriteAllText(
                Path.Combine(project, "ProjectSettings", "ProjectVersion.txt"),
                "m_EditorVersion: " + UnityVersion + "\nm_EditorVersionWithRevision: " + UnityVersion + " (0123456789ab)\n");
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// The Unity of the project's version is taken from the folder that is set in Unity Hub.
        /// </summary>
        [TestMethod]
        public void UnityNotNamed_IsFoundInTheFolderOfTheHub()
        {
            string editors = Path.Combine(root, "editors with a space");
            string unity = Binary(editors);
            Directory.CreateDirectory(Path.GetDirectoryName(unity)!);
            File.WriteAllText(unity, "");
            HubInstallsTo(editors);

            (int code, string output, string errors) = Run("check", "--project", project);

            code.ShouldBe(3, errors);
            output.ShouldContain("uni-mutation: Unity: " + unity);
            errors.ShouldContain("no csc.dll under ");
        }

        /// <summary>
        /// When that Unity is not installed, the error names the version and the option.
        /// </summary>
        [TestMethod]
        public void UnityNotInstalled_IsAUsageError()
        {
            HubInstallsTo(root);

            (int code, string _, string errors) = Run("check", "--project", project);

            code.ShouldBe(64);
            errors.ShouldContain("Unity " + UnityVersion);
            errors.ShouldContain("--unity");
        }

        /// <summary>
        /// A folder that does not say which Unity it is for is most likely not the project that was meant.
        /// </summary>
        [TestMethod]
        public void ProjectWithoutAVersion_IsAUsageError()
        {
            File.Delete(Path.Combine(project, "ProjectSettings", "ProjectVersion.txt"));

            (int code, string _, string errors) = Run("check", "--project", project);

            code.ShouldBe(64);
            errors.ShouldContain("ProjectVersion.txt");
            errors.ShouldContain("--unity");
        }

        /// <summary>
        /// A Unity that is named is the one to use, whatever is installed.
        /// </summary>
        [TestMethod]
        public void UnityNamed_IsNotLookedFor()
        {
            string named = Binary(Path.Combine(root, "named"));

            (int code, string output, string errors) = Run("check", "--project", project, "--unity", named);

            code.ShouldBe(3, errors);
            output.ShouldBeEmpty();
            errors.ShouldContain("no csc.dll under ");
            errors.ShouldContain(Path.Combine(root, "named"));
        }

        private (int Code, string Output, string Errors) Run(params string[] args)
        {
            return EntryScriptRun.Run(args, new Dictionary<string, string>
            {
                ["HOME"] = root,
                ["XDG_CONFIG_HOME"] = Path.Combine(root, ".config"),
                ["APPDATA"] = Path.Combine(root, "AppData"),
            });
        }

        private static string Binary(string editors)
        {
            string[] parts = OperatingSystem.IsWindows() ? new[] { "Editor", "Unity.exe" }
                : OperatingSystem.IsMacOS() ? new[] { "Unity.app", "Contents", "MacOS", "Unity" }
                : new[] { "Editor", "Unity" };
            return Path.Combine(new[] { editors, UnityVersion }.Concat(parts).ToArray());
        }

        private void HubInstallsTo(string editors)
        {
            string settings = OperatingSystem.IsWindows() ? Path.Combine(root, "AppData", "UnityHub")
                : OperatingSystem.IsMacOS() ? Path.Combine(root, "Library", "Application Support", "UnityHub")
                : Path.Combine(root, ".config", "UnityHub");
            Directory.CreateDirectory(settings);
            File.WriteAllText(Path.Combine(settings, "secondaryInstallPath.json"), JsonSerializer.Serialize(editors));
        }
    }
}
