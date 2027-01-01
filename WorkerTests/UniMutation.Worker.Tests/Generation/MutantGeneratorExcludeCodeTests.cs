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
    public sealed class MutantGeneratorExcludeCodeTests
    {
        private string root = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-exclude-code-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// The mutants in the statements that match do not run. They stay in the list and say why, as the others of the file do
        /// not depend on them.
        /// </summary>
        [TestMethod]
        public void Generate_ExcludeCode_IgnoresTheMutantsOfTheMatchingStatements()
        {
            GenerationResult result = MutantGenerator.Generate(Request(@"^Log\."));

            result.Mutants.Select(mutant => mutant.OriginalText + ": " + mutant.Status + ": " + mutant.StatusReason).ShouldBe(
                new[] { "a + 1: Ignored: left out by --exclude-code", "a * 2: Pending: ", "a - 3: Pending: " }, ignoreOrder: true);
        }

        /// <summary>
        /// Code that runs only once and matches counts as left out: nobody wants to hear that it was not tested.
        /// </summary>
        [TestMethod]
        public void Generate_ExcludeCodeMatchesAStaticInitializer_NamesTheOptionAsTheReason()
        {
            PrepareRequest request = Request("^static int Kept");
            File.WriteAllText(request.Targets[0].SourceFiles[0], "class A { static int Kept = 1 + 2; static int Other = 3 + 4; }");

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.OriginalText + ": " + mutant.StatusReason).ShouldBe(
                new[] { "1 + 2: left out by --exclude-code", "3 + 4: static context: evaluated once" }, ignoreOrder: true);
        }

        /// <summary>
        /// Code that matches in one of the targets is enough, also when it has nothing to mutate: the expression is not wrong then.
        /// </summary>
        [TestMethod]
        [DataRow("^Other")]
        [DataRow(@"^return a \* 2;$")]
        public void Generate_ExcludeCodeMatchesInOneTarget_IsNoError(string excludeCode)
        {
            Should.NotThrow(() => MutantGenerator.Generate(Request(excludeCode)));
        }

        /// <summary>
        /// An expression that matches no code is an error, since what it was meant for would be mutated.
        /// </summary>
        [TestMethod]
        public void Generate_ExcludeCodeMatchesNothing_Throws()
        {
            InvalidRequestException error = Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(Request(@"^Lgo\.")));

            error.Message.ShouldBe(@"--exclude-code ^Lgo\.: no code of First, Second matches");
        }

        // Two targets, of which only the first has code that is mutated and logged.
        private PrepareRequest Request(string excludeCode)
        {
            return new PrepareRequest
            {
                ProjectRoot = root,
                Targets = new[]
                {
                    Target("First",
                        "static class Log { public static void Info(int a) { } } " +
                        "class A { int M(int a) { Log.Info(a + 1); return a * 2; } int N(int a) => a - 3; }"),
                    Target("Second", "class B { void Other() { } void M() { Other(); } }"),
                },
                MutatorTypes = new[] { "Arithmetic" },
                ExcludeCode = excludeCode,
                DryRun = true,
                SessionDirectory = Path.Combine(root, "Library", "UniMutation", "session"),
            };
        }

        private PrepareTarget Target(string name, string text)
        {
            string folder = Path.Combine(root, "Assets", name);
            Directory.CreateDirectory(folder);
            string source = Path.Combine(folder, "Code.cs");
            File.WriteAllText(source, text);
            return new PrepareTarget
            {
                AssemblyName = name,
                AsmdefDirectory = folder,
                SourceFiles = new[] { source },
                References = TestCompilation.ReferencePaths().ToArray(),
                LanguageVersion = "9.0",
            };
        }
    }
}
