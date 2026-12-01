using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.Launcher.Tests.TestSupport
{
    /// <summary>
    /// Paths in the repository that the tests run from: its root and the fake Unity built next to the tests.
    /// </summary>
    internal static class RepoPaths
    {
        /// <summary>
        /// The first folder above the test binaries that holds a Unity project, which is the repository's root.
        /// </summary>
        public static string Root()
        {
            DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null)
            {
                if (File.Exists(Path.Combine(folder.FullName, "ProjectSettings", "ProjectVersion.txt")))
                {
                    return folder.FullName;
                }

                folder = folder.Parent;
            }

            throw new InvalidOperationException("no Unity project above " + AppContext.BaseDirectory);
        }

        /// <summary>
        /// The fake Unity's executable, built with the same configuration as the tests.
        /// </summary>
        public static string FakeUnity()
        {
            // The tests run from .../LauncherTests/UniMutation.Launcher.Tests/bin/<Configuration>/net10.0/.
            DirectoryInfo framework = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            string configuration = framework.Parent!.Name;
            string name = OperatingSystem.IsWindows() ? "FakeUnity.exe" : "FakeUnity";
            string path = Path.Combine(Root(), "LauncherTests", "FakeUnity", "bin", configuration, "net10.0", name);
            if (!File.Exists(path))
            {
                Assert.Fail("build LauncherTests/FakeUnity first: " + path);
            }

            return path;
        }
    }
}
