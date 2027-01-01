using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Tests.Preparation
{
    public class TestSourcesTests
    {
        /// <summary>
        /// The sources of an assembly with tests are found without naming it. Those of one that only uses the test runner are not
        /// among them. The paths are where the files are on the disk, also in a package.
        /// </summary>
        [Test]
        public void InProject_ReturnsTheSourcesOfTheTestAssemblies()
        {
            IReadOnlyList<string> sources = TestSources.InProject(new string[0], ProjectRoot());

            string own = sources.Single(path => Path.GetFileName(path) == "TestSourcesTests.cs");
            Assert.That(File.Exists(own), Is.True, own);
            Assert.That(sources.Select(Path.GetFileName), Has.None.EqualTo("TestSources.cs"));
        }

        /// <summary>
        /// An assembly that the run names as one with tests counts as such, whatever its assembly definition says.
        /// </summary>
        [Test]
        public void InProject_NamedAssembly_IsIncluded()
        {
            IReadOnlyList<string> sources = TestSources.InProject(new[] { "UniMutation.Editor" }, ProjectRoot());

            Assert.That(sources.Select(Path.GetFileName), Has.Some.EqualTo("TestSources.cs"));
        }

        private static string ProjectRoot()
        {
            return Path.GetDirectoryName(UnityEngine.Application.dataPath);
        }
    }
}
