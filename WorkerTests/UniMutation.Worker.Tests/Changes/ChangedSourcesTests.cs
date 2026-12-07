using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Changes;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Changes
{
    [TestClass]
    public sealed class ChangedSourcesTests
    {
        private const string Target = "project/Assets/Target";

        private GitRepository repository = null!;

        [TestInitialize]
        public void SetUp()
        {
            repository = new GitRepository();
        }

        [TestCleanup]
        public void TearDown()
        {
            repository.Dispose();
        }

        /// <summary>
        /// A source counts as changed whether the change is committed, staged or neither, and whether git knows the file
        /// yet. The sources keep the order they were given in, and the untouched ones are left out.
        /// </summary>
        [TestMethod]
        public void Since_ReturnsCommittedStagedModifiedAndNewSources()
        {
            string untouched = repository.Write(Target + "/Untouched.cs", "class Untouched { }");
            string committed = repository.Write(Target + "/Committed.cs", "class Committed { }");
            string staged = repository.Write(Target + "/Sub/Staged.cs", "class Staged { }");
            string modified = repository.Write(Target + "/Modified.cs", "class Modified { }");
            repository.Commit();
            repository.Git("tag", "base");
            repository.Write(Target + "/Committed.cs", "class Committed { int a; }");
            repository.Commit();
            repository.Write(Target + "/Sub/Staged.cs", "class Staged { int a; }");
            repository.Git("add", "--all");
            repository.Write(Target + "/Modified.cs", "class Modified { int a; }");
            string created = repository.Write(Target + "/Created.cs", "class Created { }");

            ChangedSources.Since("base", Folder(Target), new[] { untouched, staged, created, modified, committed })
                .ShouldBe(new[] { staged, created, modified, committed });
        }

        /// <summary>
        /// The changes are counted from where the branch left the revision, so what the other branch changed since then
        /// is not this branch's change.
        /// </summary>
        [TestMethod]
        public void Since_RevisionMovedOn_LeavesOutItsOwnChanges()
        {
            string ours = repository.Write(Target + "/Ours.cs", "class Ours { }");
            string theirs = repository.Write(Target + "/Theirs.cs", "class Theirs { }");
            repository.Commit();
            repository.Git("checkout", "--quiet", "-b", "other");
            repository.Write(Target + "/Theirs.cs", "class Theirs { int a; }");
            repository.Commit();
            repository.Git("checkout", "--quiet", "work");
            repository.Write(Target + "/Ours.cs", "class Ours { int a; }");
            repository.Commit();

            ChangedSources.Since("other", Folder(Target), new[] { ours, theirs }).ShouldBe(new[] { ours });
        }

        /// <summary>
        /// An assembly definition reference adds sources from outside the target's folder, and their changes count too.
        /// </summary>
        [TestMethod]
        public void Since_SourceOutsideTheTargetFolder_IsIncluded()
        {
            string inside = repository.Write(Target + "/Inside.cs", "class Inside { }");
            string outside = repository.Write("project/Assets/Referenced/Outside.cs", "class Outside { }");
            repository.Commit();
            repository.Write("project/Assets/Referenced/Outside.cs", "class Outside { int a; }");

            ChangedSources.Since("HEAD", Folder(Target), new[] { inside, outside }).ShouldBe(new[] { outside });
        }

        /// <summary>
        /// A name git would print in quotes, with a space or characters outside ASCII, is still found.
        /// </summary>
        [TestMethod]
        [DataRow("With Space.cs")]
        [DataRow("変更.cs")]
        public void Since_NameGitQuotes_IsFound(string name)
        {
            string tracked = repository.Write(Target + "/" + name, "class A { }");
            repository.Commit();
            repository.Write(Target + "/" + name, "class A { int a; }");
            string created = repository.Write(Target + "/New " + name, "class B { }");

            ChangedSources.Since("HEAD", Folder(Target), new[] { tracked, created }).ShouldBe(new[] { tracked, created });
        }

        /// <summary>
        /// With nothing changed, no source is returned; an empty result never stands for every source.
        /// </summary>
        [TestMethod]
        public void Since_NothingChanged_ReturnsNoSource()
        {
            string source = repository.Write(Target + "/A.cs", "class A { }");
            repository.Commit();

            ChangedSources.Since("HEAD", Folder(Target), new[] { source }).ShouldBeEmpty();
        }

        /// <summary>
        /// A revision git does not know stops with the revision and git's own reason.
        /// </summary>
        [TestMethod]
        public void Since_UnknownRevision_Throws()
        {
            string source = repository.Write(Target + "/A.cs", "class A { }");
            repository.Commit();

            InvalidRequestException exception = Should.Throw<InvalidRequestException>(
                () => ChangedSources.Since("no-such-branch", Folder(Target), new[] { source }));

            exception.Message.ShouldContain("--since no-such-branch");
            exception.Message.ShouldContain("Not a valid object name no-such-branch");
        }

        /// <summary>
        /// A revision without a commit in common, as a shallow clone can leave it, stops with that reason, since git
        /// itself says nothing about it.
        /// </summary>
        [TestMethod]
        public void Since_NoCommonCommit_Throws()
        {
            string source = repository.Write(Target + "/A.cs", "class A { }");
            repository.Commit();
            repository.Git("checkout", "--quiet", "--orphan", "unrelated");
            // The same content committed in the same second would be the same commit as the one on "work".
            repository.Write(Target + "/A.cs", "class A { int a; }");
            repository.Commit();

            InvalidRequestException exception = Should.Throw<InvalidRequestException>(
                () => ChangedSources.Since("work", Folder(Target), new[] { source }));

            exception.Message.ShouldContain("--since work");
            exception.Message.ShouldContain("no commit in common");
        }

        /// <summary>
        /// A target outside any git repository stops with git's reason instead of counting as unchanged.
        /// </summary>
        [TestMethod]
        public void Since_NotARepository_Throws()
        {
            string folder = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string source = Path.Combine(folder, "A.cs");
                File.WriteAllText(source, "class A { }");

                InvalidRequestException exception = Should.Throw<InvalidRequestException>(
                    () => ChangedSources.Since("HEAD", folder, new[] { source }));

                exception.Message.ShouldContain("not a git repository");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private string Folder(string relativePath)
        {
            return Path.GetFullPath(Path.Combine(repository.Root, relativePath));
        }
    }
}
