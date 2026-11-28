using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// Where the E2E tests find the Unity Editor and the project, from environment variables.
    /// </summary>
    internal static class E2EEnvironment
    {
        /// <summary>
        /// The Unity binary in UNIMUTATION_E2E_UNITY. Without it the test is skipped, except in CI, where it fails so a
        /// broken setup does not pass as skipped.
        /// </summary>
        public static string Unity()
        {
            string? unity = Environment.GetEnvironmentVariable("UNIMUTATION_E2E_UNITY");
            if (!string.IsNullOrEmpty(unity))
            {
                return unity;
            }

            if (Environment.GetEnvironmentVariable("CI") == "true")
            {
                Assert.Fail("UNIMUTATION_E2E_UNITY is not set");
            }

            Assert.Inconclusive("set UNIMUTATION_E2E_UNITY to a Unity binary");
            return "";
        }

        /// <summary>
        /// The project in UNIMUTATION_E2E_PROJECT, or else the repository these tests were built from.
        /// </summary>
        public static string Project()
        {
            string? project = Environment.GetEnvironmentVariable("UNIMUTATION_E2E_PROJECT");
            if (!string.IsNullOrEmpty(project))
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(project));
            }

            DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "ProjectSettings", "ProjectVersion.txt")))
            {
                folder = folder.Parent;
            }

            if (folder == null)
            {
                throw new InvalidOperationException("no Unity project above " + AppContext.BaseDirectory);
            }

            return folder.FullName;
        }

        /// <summary>
        /// --nographics when UNIMUTATION_E2E_NOGRAPHICS is 1, for Linux machines without a display.
        /// </summary>
        public static IReadOnlyList<string> ExtraArguments()
        {
            return Environment.GetEnvironmentVariable("UNIMUTATION_E2E_NOGRAPHICS") == "1"
                ? new[] { "--nographics" }
                : Array.Empty<string>();
        }
    }
}
