using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Tests.Changes;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public sealed class MutantGeneratorSinceTests
    {
        private const string ChangedPath = "Assets/Target/Changed.cs";

        // Everything generation would rewrite in a file it mutates: a loop, a static initializer and a directive.
        private const string Untouched = @"
static class Untouched
{
    public static int[] Values { get; } = System.Array.Empty<int>();
    public static int Count(int a)
    {
#if SOMETHING
        a++;
#endif
        while (a < 10) { a = a + 1; }
        return a;
    }
}";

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
        /// With a revision, only the sources changed since it are mutated and rewritten. The others are still compiled,
        /// since the changed ones use them, and stay as they are.
        /// </summary>
        [TestMethod]
        public void Generate_Since_MutatesOnlyTheChangedSources()
        {
            PrepareRequest request = Request();
            string changed = repository.Write(ChangedPath, "class Changed { int M(int a) { return Untouched.Count(a) + 2; } }");

            GenerationResult result = MutantGenerator.Generate(request);

            MutantRecord mutant = result.Mutants.ShouldHaveSingleItem();
            mutant.OriginalText.ShouldBe("Untouched.Count(a) + 2");
            mutant.Status.ShouldBe("Pending");
            result.ModifiedFiles.ShouldHaveSingleItem().Path.ShouldBe(changed);
            result.Changes.Files.Select(file => file.RelativePath).ShouldBe(new[] { ChangedPath });
            string untouched = File.ReadAllText(request.Targets[0].SourceFiles.Single(path => path != changed));
            TestCompilation.Errors(new[] { result.ModifiedFiles[0].NewText, untouched, result.Switches.Single().Text }).ShouldBeEmpty();
        }

        /// <summary>
        /// In a source that changed, only the mutants of the members whose code changed are to run. The others stay in the list and
        /// say why they do not run, and a loop outside the changed members still has its guard, since a mutant can make it run
        /// forever.
        /// </summary>
        [TestMethod]
        public void Generate_SinceWithOneMemberChanged_RunsOnlyItsMutants()
        {
            PrepareRequest request = Request();
            string path = request.Targets[0].SourceFiles.Single(source => source.EndsWith("Untouched.cs"));
            File.WriteAllText(path, Untouched.TrimEnd('}') + "\n    // new\n    public static int New(int a) { return a * 2; }\n}");

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Single(mutant => mutant.Status == "Pending").OriginalText.ShouldBe("a * 2");
            result.Mutants.Where(mutant => mutant.Status != "Pending").Select(mutant => mutant.Status + ": " + mutant.StatusReason).Distinct()
                .ShouldBe(new[] { "Ignored: not changed since the revision" });
            result.Mutants.Count.ShouldBeGreaterThan(2);
            result.Changes.Files.Select(file => file.RelativePath).ShouldBe(new[] { "Assets/Target/Untouched.cs" });
            result.ModifiedFiles.ShouldHaveSingleItem().NewText.ShouldContain("MutantSwitch.LoopTick()");
        }

        /// <summary>
        /// Code that runs only once cannot run with its mutants, changed or not. Only for the changed code that is the reason, so
        /// that the report can tell which changes were not tested.
        /// </summary>
        [TestMethod]
        public void Generate_SinceWithAStaticInitializerChanged_NamesTheReasonOnlyForIt()
        {
            PrepareRequest request = Request();
            string path = repository.Write(ChangedPath, "class Changed { static int First = 1 + 2; static int Second = 3 + 4; }");
            repository.Commit();
            File.WriteAllText(path, "class Changed { static int First = 1 + 2; static int Second = 3 + 5; }");

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.OriginalText + ": " + mutant.Status + ": " + mutant.StatusReason).ShouldBe(
                new[] { "1 + 2: Ignored: not changed since the revision", "3 + 5: Ignored: static context: evaluated once" }, ignoreOrder: true);
        }

        /// <summary>
        /// A source in which only comments changed has nothing to run, and stays as it is.
        /// </summary>
        [TestMethod]
        public void Generate_SinceWithOnlyACommentChanged_HasNothingToRun()
        {
            PrepareRequest request = Request();
            File.AppendAllText(request.Targets[0].SourceFiles[0], "// new");

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldAllBe(mutant => mutant.Status == "Ignored");
            result.ModifiedFiles.ShouldBeEmpty();
            result.Changes.Files.Select(file => file.RelativePath).ShouldBe(new[] { ChangedPath });
        }

        /// <summary>
        /// With a revision and nothing changed since it, there are no mutants, instead of those of every source.
        /// </summary>
        [TestMethod]
        public void Generate_SinceWithNothingChanged_HasNoMutants()
        {
            GenerationResult result = MutantGenerator.Generate(Request());

            result.Mutants.ShouldBeEmpty();
            result.ModifiedFiles.ShouldBeEmpty();
            result.Changes.Files.ShouldBeEmpty();
        }

        /// <summary>
        /// A changed C# file that is in no target gets no mutant and is named, so that it does not go unnoticed. Those of the
        /// tests are not, and nothing is without a revision.
        /// </summary>
        [TestMethod]
        [DataRow("HEAD", "Assets/Other/Other.cs")]
        [DataRow("", "")]
        public void Generate_ChangeOutsideTheTargets_IsNamedWithARevision(string since, string expected)
        {
            PrepareRequest request = Request();
            request.Since = since;
            repository.Write(ChangedPath, "class Changed { int M(int a) { return Untouched.Count(a) + 2; } }");
            repository.Write("Assets/Other/Other.cs", "class Other { }");
            request.TestFiles = new[] { repository.Write("Assets/Tests/ChangedTests.cs", "class ChangedTests { }") };

            GenerationResult result = MutantGenerator.Generate(request);

            string.Join(",", result.Changes.OutsideTargets).ShouldBe(expected);
        }

        /// <summary>
        /// The changed lines are known for each source, and up to 20 files in no target are only named. Of more, the folders are
        /// counted, too.
        /// </summary>
        [TestMethod]
        [DataRow(20, "")]
        [DataRow(21, "Assets/Other: 21")]
        public void Generate_Since_TellsWhereTheChangesAre(int filesOutside, string folders)
        {
            PrepareRequest request = Request();
            repository.Write(ChangedPath, "class Changed { int M(int a) { return Untouched.Count(a) + 1; }\n// new\n}");
            for (int number = 0; number < filesOutside; number++)
            {
                repository.Write("Assets/Other/C" + number + ".cs", "");
            }

            ChangesRecord changes = MutantGenerator.Generate(request).Changes;

            changes.Files.ShouldHaveSingleItem().Lines.Select(range => (range.Start, range.End)).ShouldBe(new[] { (1, 3) });
            changes.OutsideTargets.Length.ShouldBe(filesOutside);
            string.Join(", ", changes.OutsideFolders.Select(folder => folder.Path + ": " + folder.Files)).ShouldBe(folders);
        }

        // Two committed sources, and a request for what changed since that commit.
        private PrepareRequest Request()
        {
            string changed = repository.Write(ChangedPath, "class Changed { int M(int a) { return Untouched.Count(a) + 1; } }");
            string untouched = repository.Write("Assets/Target/Untouched.cs", Untouched);
            repository.Commit();
            return new PrepareRequest
            {
                ProjectRoot = repository.Root,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = Path.GetDirectoryName(changed)!,
                        SourceFiles = new[] { changed, untouched },
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                    },
                },
                MutatorTypes = new[] { "Arithmetic", "Equality", "Update" },
                Since = "HEAD",
                DryRun = true,
                SessionDirectory = Path.Combine(repository.Root, "Library", "UniMutation", "session"),
            };
        }
    }
}
