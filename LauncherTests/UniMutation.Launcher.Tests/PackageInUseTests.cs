using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class PackageInUseTests
    {
        private const string Name = "io.github.hatayama.unimutation";
        private const string Url = "https://github.com/hatayama/UniMutation.git?path=Packages/src";
        private const string OldHash = "1111111111aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string NewHash = "2222222222bbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        private LauncherFixture fixture = null!;

        [TestInitialize]
        public void SetUp()
        {
            fixture = new LauncherFixture();
        }

        [TestCleanup]
        public void TearDown()
        {
            fixture.Dispose();
        }

        /// <summary>
        /// Unity has installed what the project asks for: a release or a branch, in a folder named after the commit as in Unity
        /// 2022, or after the content as in Unity 6.
        /// </summary>
        [TestMethod]
        [DataRow("1111111111", Url + "#v0.7.0")]
        [DataRow("1111111111", Url)]
        [DataRow("1111111111", Url + "#main")]
        [DataRow("cccccccccccc", Url + "#v0.7.0")]
        [DataRow("cccccccccccc", Url)]
        public void Outdated_PackageOfTheLockFile_IsNull(string folder, string url)
        {
            Ask(url, url, OldHash);

            Installed(folder).Outdated(fixture.Project).ShouldBeNull();
        }

        /// <summary>
        /// The manifest asks for another release than the one Unity has last resolved, as after an edit by hand.
        /// </summary>
        [TestMethod]
        public void Outdated_ManifestChangedSinceUnityResolvedIt_SaysWhatToDo()
        {
            Ask(Url + "#v0.8.0", Url + "#v0.7.0", OldHash);

            Installed("1111111111").Outdated(fixture.Project).ShouldBe(
                "this is UniMutation 0.7.0, but the project asks for " + Url + "#v0.8.0, which Unity has not installed yet. " +
                "Open the project in Unity once (with -batchmode -quit is enough) and run the script of the new version, " +
                "which is in another folder of Library/PackageCache");
        }

        /// <summary>
        /// Both files ask for the other release, as after pulling the change of someone else. The commit tells in Unity 2022, and
        /// the tag in Unity 6, where the folder is not named after the commit.
        /// </summary>
        [TestMethod]
        [DataRow("1111111111", Url)]
        [DataRow("1111111111", Url + "#v0.8.0")]
        [DataRow("cccccccccccc", Url + "#v0.8.0")]
        public void Outdated_LockFileChangedSinceUnityInstalledIt_IsNoticed(string folder, string url)
        {
            Ask(url, url, NewHash);

            Installed(folder).Outdated(fixture.Project).ShouldNotBeNull().ShouldContain("the project asks for " + url);
        }

        /// <summary>
        /// A tag of another repository need not be the version of the package, so nothing is said about it: the run would be refused
        /// for good.
        /// </summary>
        [TestMethod]
        public void Outdated_TagOfAnotherRepository_IsNull()
        {
            const string fork = "https://example.com/fork.git?path=Packages/src#v9.9.9";
            Ask(fork, fork, OldHash);

            Installed("cccccccccccc").Outdated(fixture.Project).ShouldBeNull();
        }

        /// <summary>
        /// A package that Unity did not install into the cache of the project, such as an embedded one, is always the one in use.
        /// </summary>
        [TestMethod]
        public void Outdated_PackageOutsideTheCache_IsNull()
        {
            Ask(Url + "#v0.8.0", Url + "#v0.7.0", OldHash);

            Package(Path.Combine(fixture.Project, "Packages", Name)).Outdated(fixture.Project).ShouldBeNull();
        }

        /// <summary>
        /// Without the files, or with files that cannot be read, there is nothing to compare with, and Unity is the one to complain.
        /// </summary>
        [TestMethod]
        public void Outdated_NoReadableFiles_IsNull()
        {
            PackageInUse package = Installed("1111111111");

            package.Outdated(fixture.Project).ShouldBeNull();

            Ask(Url, Url, NewHash);
            File.WriteAllText(Path.Combine(fixture.Project, "Packages", "packages-lock.json"), "{");
            package.Outdated(fixture.Project).ShouldBeNull();
        }

        /// <summary>
        /// The launcher does not know its package when something else than the entry scripts starts it.
        /// </summary>
        [TestMethod]
        public void Outdated_UnknownPackage_IsNull()
        {
            Ask(Url, Url, NewHash);
            PackageInUse package = new PackageInUse("");

            package.Version.ShouldBe("");
            package.Outdated(fixture.Project).ShouldBeNull();
        }

        /// <summary>
        /// A run is refused before it launches Unity, which would install the other version in the middle of it. The same goes for an
        /// option that only the other version knows, and the usage of the old one is no help then.
        /// </summary>
        [TestMethod]
        [DataRow("run", "--target", "T", "--tests", "U")]
        [DataRow("dry-run", "--target", "T", "--tests", "U")]
        [DataRow("check", "--target", "T", "--tests", "U")]
        [DataRow("run", "--option-of-the-future", "1", "--tests", "U")]
        public void Run_OutdatedPackage_IsRefused(params string[] args)
        {
            Ask(Url, Url, NewHash);
            fixture.SetEnvironment("UNIMUTATION_PACKAGE", InstalledFolder("1111111111"));

            LauncherResult result = fixture.Run(args);

            result.Code.ShouldBe(64);
            result.Errors.ShouldStartWith("uni-mutation: this is UniMutation 0.7.0, but the project asks for ");
            result.Errors.ShouldNotContain("usage:");
            File.Exists(fixture.FakeArgs).ShouldBeFalse("Unity was launched");
        }

        /// <summary>
        /// The files of a run that was stopped can be put back whatever the project asks for now.
        /// </summary>
        [TestMethod]
        public void Restore_OutdatedPackage_IsNotRefused()
        {
            Ask(Url, Url, NewHash);
            fixture.SetEnvironment("UNIMUTATION_PACKAGE", InstalledFolder("1111111111"));

            fixture.Run("restore").Code.ShouldBe(0);
        }

        /// <summary>
        /// A usage error names the version, which tells why an option is unknown, and the command that explains the options.
        /// </summary>
        [TestMethod]
        public void UsageError_NamesTheVersionAndTheHelp()
        {
            fixture.SetEnvironment("UNIMUTATION_PACKAGE", InstalledFolder("1111111111"));
            fixture.SetEnvironment("UNIMUTATION_ENTRY", "sh \"uni-mutation.sh\"");

            LauncherResult result = fixture.Run("run", "--option-of-the-future", "1");

            result.Code.ShouldBe(64);
            result.Errors.ShouldStartWith("uni-mutation: unknown option --option-of-the-future\n".ReplaceLineEndings());
            result.Errors.ShouldContain("UniMutation 0.7.0");
            result.Errors.ShouldContain("sh \"uni-mutation.sh\" --help");
        }

        private PackageInUse Installed(string folder)
        {
            return new PackageInUse(InstalledFolder(folder));
        }

        private string InstalledFolder(string folder)
        {
            string path = Path.Combine(fixture.Project, "Library", "PackageCache", Name + "@" + folder);
            Package(path);
            return path;
        }

        private static PackageInUse Package(string path)
        {
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "package.json"), "{ \"name\": \"" + Name + "\", \"version\": \"0.7.0\" }");
            return new PackageInUse(path);
        }

        // What the manifest asks for, and what Unity or someone else has written to the lock file.
        private void Ask(string manifestUrl, string lockedUrl, string hash)
        {
            string packages = Path.Combine(fixture.Project, "Packages");
            Directory.CreateDirectory(packages);
            File.WriteAllText(
                Path.Combine(packages, "manifest.json"), "{ \"dependencies\": { \"" + Name + "\": \"" + manifestUrl + "\" } }");
            File.WriteAllText(
                Path.Combine(packages, "packages-lock.json"),
                "{ \"dependencies\": { \"" + Name + "\": { \"version\": \"" + lockedUrl + "\", \"depth\": 0, \"source\": \"git\", " +
                "\"dependencies\": {}, \"hash\": \"" + hash + "\" } } }");
        }
    }
}
