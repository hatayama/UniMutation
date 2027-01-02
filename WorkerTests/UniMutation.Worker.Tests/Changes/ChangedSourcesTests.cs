using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

            IReadOnlyList<ChangedSource> changed =
                ChangedSources.Since("base", Folder(Target), new[] { untouched, staged, created, modified, committed });

            changed.Select(source => source.Path).ShouldBe(new[] { staged, created, modified, committed });
            changed.Select(source => source.TextBefore).ShouldBe(
                new[] { "class Staged { }", null, "class Modified { }", "class Committed { }" });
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

            Paths("other", ours, theirs).ShouldBe(new[] { ours });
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

            Paths("HEAD", inside, outside).ShouldBe(new[] { outside });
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

            Paths("HEAD", tracked, created).ShouldBe(new[] { tracked, created });
        }

        /// <summary>
        /// A source that moved is compared with what it was under its old name, so that only what changed in it counts. One that
        /// moved into the target from elsewhere in the repository is taken as new.
        /// </summary>
        [TestMethod]
        public void Since_RenamedSource_HasTheTextOfTheOldName()
        {
            const string Text = "class A\n{\n    int a;\n    int b;\n    int c;\n    int d;\n}\n";
            repository.Write(Target + "/Old Name.cs", Text);
            repository.Write("project/Elsewhere/B.cs", "class B\n{\n    long a;\n    long b;\n    long c;\n    long d;\n}\n");
            repository.Commit();
            repository.Git("mv", Target + "/Old Name.cs", Target + "/New.cs");
            repository.Git("mv", "project/Elsewhere/B.cs", Target + "/B.cs");
            string moved = repository.Write(Target + "/New.cs", Text + "// new\n");
            string added = Path.Combine(Folder(Target), "B.cs");

            IReadOnlyList<ChangedSource> changed = ChangedSources.Since("HEAD", Folder(Target), new[] { moved, added });

            changed.Select(source => source.Path).ShouldBe(new[] { moved, added });
            changed.Select(source => source.TextBefore).ShouldBe(new[] { Text, null });
        }

        /// <summary>
        /// The lines that are new or changed are known as the file is now, whatever the line ends are. Removed ones are not in it any
        /// more, and comparing goes on from the old name of a file.
        /// </summary>
        [TestMethod]
        public void Since_ChangedLines_AreThoseOfTheFileAsItIsNow()
        {
            const string Text = "class A\n{\n    int a;\n    int b;\n    int c;\n    int d;\n    int e;\n}\n";
            repository.Write(Target + "/Old Name.cs", Text);
            string shorter = repository.Write(Target + "/Shorter.cs", Text);
            repository.Commit();
            repository.Git("mv", Target + "/Old Name.cs", Target + "/New.cs");
            string moved = repository.Write(
                Target + "/New.cs", "class A\r\n{\r\n    int a;\r\n    long b;\r\n    int c;\r\n    int e;\r\n    int f;\r\n    int g;\r\n}\r\n");
            repository.Write(Target + "/Shorter.cs", Text.Replace("    int c;\n", ""));
            string created = repository.Write(Target + "/Created.cs", "class B\n{\n}\n");

            IReadOnlyList<ChangedSource> changed = ChangedSources.Since("HEAD", Folder(Target), new[] { moved, shorter, created });

            LinesOf(changed).ShouldBe(new[] { "4-4,7-8", "", "1-3" });
        }

        /// <summary>
        /// Git can be told to show changes that are near each other as one, with the lines in between. Those did not change.
        /// </summary>
        [TestMethod]
        public void Since_GitJoinsChangesNearEachOther_LeavesOutTheLinesBetween()
        {
            string added = repository.Write(Target + "/Added.cs", "// a\n// b\n// c\n// d\n");
            string removed = repository.Write(Target + "/Removed.cs", "// a\n// b\n// c\n// d\n// e\n");
            repository.Commit();
            repository.Write(Target + "/Added.cs", "// a\n// new\n// b\n// new\n// c\n// d\n");
            repository.Write(Target + "/Removed.cs", "// a\n// c\n// e\n");
            repository.Git("config", "diff.interHunkContext", "3");

            LinesOf(ChangedSources.Since("HEAD", Folder(Target), new[] { added, removed })).ShouldBe(new[] { "2-2,4-4", "" });
        }

        /// <summary>
        /// The variable with which git shows more lines around each change does not make them count as changed.
        /// </summary>
        [TestMethod]
        public void Since_GitShowsLinesAroundChanges_LeavesThemOut()
        {
            const string Variable = "GIT_DIFF_OPTS";
            string source = repository.Write(Target + "/A.cs", "// a\n// b\n// c\n");
            repository.Commit();
            repository.Write(Target + "/A.cs", "// a\n// new\n// c\n");
            string? before = Environment.GetEnvironmentVariable(Variable);
            Environment.SetEnvironmentVariable(Variable, "--unified=3");
            try
            {
                LinesOf(ChangedSources.Since("HEAD", Folder(Target), new[] { source })).ShouldBe(new[] { "2-2" });
            }
            finally
            {
                Environment.SetEnvironmentVariable(Variable, before);
            }
        }

        /// <summary>
        /// The lines are those of the compiler, which the mutants have, too. It also ends a line at a lone carriage return, and git
        /// does not.
        /// </summary>
        [TestMethod]
        [DataRow("// a\r// b\n// c\n", "// a\r// b\n// new\n", "3-3")]
        [DataRow("// a\r// b\n// c\n", "// a\r// new\n// c\n", "1-2")]
        [DataRow("// a\r// b\r// c", "// a\r// new\r// c", "1-3")]
        [DataRow(null, "// a\r// b\n// c\n", "1-3")]
        public void Since_LoneCarriageReturns_CountAsTheCompilerCounts(string? before, string now, string expected)
        {
            if (before != null)
            {
                repository.Write(Target + "/A.cs", before);
            }

            repository.Write(Target + "/Other.cs", "");
            repository.Commit();
            string source = repository.Write(Target + "/A.cs", now);

            LinesOf(ChangedSources.Since("HEAD", Folder(Target), new[] { source })).ShouldBe(new[] { expected });
        }

        /// <summary>
        /// In UTF-16 a half of another character can look like a line feed to git, which then counts more lines than there are. Rather
        /// than wrong lines, all of them count as changed.
        /// </summary>
        [TestMethod]
        [DataRow(false, "a", "3-3")]
        [DataRow(true, "a", "3-3")]
        [DataRow(false, "\u4e0a", "1-4")]
        [DataRow(true, "\u4e0a", "1-4")]
        public void Since_Utf16_NeverNamesOtherLinesThanThoseThatChanged(bool bigEndian, string letter, string expected)
        {
            Encoding encoding = new UnicodeEncoding(bigEndian, true);
            string text = "// " + letter + "\n// b\n// c\n// d\n";
            string source = repository.Write(Target + "/A.cs", "");
            File.WriteAllText(source, text, encoding);
            repository.Commit();
            File.WriteAllText(source, text.Replace("// c", "// new"), encoding);

            LinesOf(ChangedSources.Since("HEAD", Folder(Target), new[] { source })).ShouldBe(new[] { expected });
        }

        /// <summary>
        /// When only the case of a name changed and git was not told, it has the old name as gone and the new one as a file it does
        /// not know. The old one is not looked for.
        /// </summary>
        [TestMethod]
        public void Since_RenamedToAnotherCase_TakesTheNewFile()
        {
            string old = repository.Write(Target + "/name.cs", "// a\n// b\n");
            repository.Commit();
            if (File.Exists(Path.Combine(Folder(Target), "NAME.cs")))
            {
                Assert.Inconclusive("this disk does not tell names apart by case");
            }

            File.Delete(old);
            string source = repository.Write(Target + "/Name.cs", "// a\n// b\n");

            LinesOf(ChangedSources.Since("HEAD", Folder(Target), new[] { source })).ShouldBe(new[] { "1-2" });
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

        /// <summary>
        /// The C# files of the repository that changed and are not among the known ones are found wherever they are, also next to
        /// the project and in folders that Unity ignores. Unchanged, ignored and deleted ones are not, nor are other kinds of files.
        /// </summary>
        [TestMethod]
        public void OutsideTargets_ReturnsTheOtherChangedCSharpFilesOfTheRepository()
        {
            string known = repository.Write(Target + "/Known.cs", "class Known { }");
            repository.Write("project/Assets/Other/Unchanged.cs", "class Unchanged { }");
            string other = repository.Write("project/Assets/Other/Other.cs", "class Other { }");
            string hidden = repository.Write("project/Assets/Target/Tools~/Hidden.cs", "class Hidden { }");
            string deleted = repository.Write("project/Assets/Other/Deleted.cs", "class Deleted { }");
            repository.Write("project/Assets/Other/Readme.txt", "text");
            repository.Write(".gitignore", "Library/\n");
            repository.Commit();
            repository.Write(Target + "/Known.cs", "class Known { int a; }");
            repository.Write("project/Assets/Other/Other.cs", "class Other { int a; }");
            repository.Write("project/Assets/Target/Tools~/Hidden.cs", "class Hidden { int a; }");
            File.Delete(deleted);
            repository.Write("project/Assets/Other/Readme.txt", "other text");
            string created = repository.Write("shared/Created.cs", "class Created { }");
            repository.Write("project/Library/Cached.cs", "class Cached { }");

            ChangedSources.OutsideTargets("HEAD", new[] { Folder(Target) }, new[] { known }).ShouldBe(new[] { other, hidden, created });
        }

        /// <summary>
        /// Targets in the same repository do not make its files appear twice.
        /// </summary>
        [TestMethod]
        public void OutsideTargets_SeveralTargetsInOneRepository_ReturnsEachFileOnce()
        {
            repository.Write(Target + "/A.cs", "class A { }");
            repository.Write("project/Assets/Second/B.cs", "class B { }");
            repository.Commit();
            string created = repository.Write("project/Assets/Other/C.cs", "class C { }");

            ChangedSources.OutsideTargets("HEAD", new[] { Folder(Target), Folder("project/Assets/Second"), repository.Root }, Array.Empty<string>())
                .ShouldBe(new[] { created });
        }

        /// <summary>
        /// The folders above a target that a symbolic link leads to are not those of its repository, which may not even know the
        /// revision. Nothing is listed then, and the run goes on.
        /// </summary>
        [TestMethod]
        public void OutsideTargets_TargetBehindASymbolicLink_ReturnsNothing()
        {
            repository.Write("source/A.cs", "class A { }");
            repository.Commit();
            repository.Write("source/B.cs", "class B { }");
            using GitRepository project = new GitRepository();
            project.Write("Assets/C.cs", "class C { }");
            string link = Path.Combine(project.Root, "Linked");
            try
            {
                Directory.CreateSymbolicLink(link, Folder("source"));
            }
            catch (IOException) when (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("this account may not create symbolic links");
            }

            try
            {
                ChangedSources.OutsideTargets("HEAD", new[] { link }, Array.Empty<string>()).ShouldBeEmpty();
            }
            finally
            {
                Directory.Delete(link);
            }
        }

        private IEnumerable<string> Paths(string revision, params string[] sources)
        {
            return ChangedSources.Since(revision, Folder(Target), sources).Select(source => source.Path);
        }

        private static IEnumerable<string> LinesOf(IReadOnlyList<ChangedSource> changed)
        {
            return changed.Select(source => string.Join(",", source.ChangedLines.Select(range => range.Start + "-" + range.End)));
        }

        private string Folder(string relativePath)
        {
            return Path.GetFullPath(Path.Combine(repository.Root, relativePath));
        }
    }
}
