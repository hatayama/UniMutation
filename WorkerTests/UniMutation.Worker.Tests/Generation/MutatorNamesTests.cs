using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class MutatorNamesTests
    {
        /// <summary>
        /// The Editor offers exactly the types the worker accepts; the two lists live in different runtimes.
        /// </summary>
        [TestMethod]
        public void EditorMutatorNames_MatchTheWorkersSupportedTypes()
        {
            string source = File.ReadAllText(Path.Combine(RepositoryRoot(), "Packages", "src", "Editor", "Preparation", "MutatorNames.cs"));
            Match all = Regex.Match(source, @"\bAll\s*=\s*\{(?<names>[^}]*)\}");
            all.Success.ShouldBeTrue("no initializer for All in MutatorNames.cs");

            List<string> editorNames = Regex.Matches(all.Groups["names"].Value, "\"([A-Za-z]+)\"")
                .Select(match => match.Groups[1].Value).ToList();

            editorNames.ShouldBe(StrykerEngine.SupportedTypes.Select(type => type.ToString()), ignoreOrder: true);
        }

        // The first folder above the test binaries that holds a Unity project, which is the repository's root.
        private static string RepositoryRoot()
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
    }
}
