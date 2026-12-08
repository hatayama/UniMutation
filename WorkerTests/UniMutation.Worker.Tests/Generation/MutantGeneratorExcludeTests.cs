using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public sealed class MutantGeneratorExcludeTests
    {
        private string root = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-exclude-" + Guid.NewGuid().ToString("N"));
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// The sources whose path in the project matches are not mutated or rewritten. The others still use them.
        /// </summary>
        [TestMethod]
        [DataRow(@"/Linked/")]
        [DataRow(@"^Assets/Target/Linked/Shared\.cs$")]
        public void Generate_Exclude_LeavesTheMatchingSourcesAlone(string exclude)
        {
            GenerationResult result = MutantGenerator.Generate(Request(exclude));

            result.Mutants.ShouldHaveSingleItem().RelativePath.ShouldBe("Assets/Target/Own.cs");
            Path.GetFileName(result.ModifiedFiles.ShouldHaveSingleItem().Path).ShouldBe("Own.cs");
        }

        /// <summary>
        /// Without an expression every source is mutated.
        /// </summary>
        [TestMethod]
        public void Generate_NoExclude_MutatesEverySource()
        {
            GenerationResult result = MutantGenerator.Generate(Request(""));

            result.Mutants.Select(mutant => mutant.RelativePath).ShouldBe(
                new[] { "Assets/Target/Linked/Shared.cs", "Assets/Target/Own.cs" }, ignoreOrder: true);
        }

        /// <summary>
        /// An expression that matches no source is an error, since the files it was meant for would be mutated. The case of
        /// the letters counts.
        /// </summary>
        [TestMethod]
        public void Generate_ExcludeMatchesNothing_Throws()
        {
            InvalidRequestException error = Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(Request("shared")));

            error.Message.ShouldBe("--exclude shared: no source file of Target matches");
        }

        private PrepareRequest Request(string exclude)
        {
            string own = Write("Assets/Target/Own.cs", "class Own { int M(int a) { return Shared.Twice(a) + 1; } }");
            string shared = Write("Assets/Target/Linked/Shared.cs", "static class Shared { public static int Twice(int a) { return a * 2; } }");
            return new PrepareRequest
            {
                ProjectRoot = root,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = Path.GetDirectoryName(own)!,
                        SourceFiles = new[] { own, shared },
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                    },
                },
                MutatorTypes = new[] { "Arithmetic" },
                Exclude = exclude,
                DryRun = true,
                SessionDirectory = Path.Combine(root, "Library", "UniMutation", "session"),
            };
        }

        private string Write(string relativePath, string text)
        {
            string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            return path;
        }
    }
}
