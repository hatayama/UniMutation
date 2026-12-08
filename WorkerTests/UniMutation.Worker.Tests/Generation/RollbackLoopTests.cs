using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Abstractions;
using Stryker.Configuration;
using Stryker.Core.Mutants;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class RollbackLoopTests
    {
        /// <summary>
        /// A mutant that does not compile (subtraction on a type that only defines addition) is rolled back, the
        /// mutants that do compile stay, and the final compilation has no errors.
        /// </summary>
        [TestMethod]
        public void Run_MutantThatDoesNotCompile_IsRolledBack()
        {
            const string Source = @"
struct V
{
    public int X;
    public static V operator +(V a, V b) { return new V { X = a.X + b.X }; }
}
class C
{
    V Add(V a, V b) { return a + b; }
}";
            CompilationContent content = MutateIntoContent(Source, out CsharpMutantOrchestrator orchestrator);
            int brokenId = orchestrator.Mutants.Single(mutant => mutant.Mutation.OriginalNode.ToString() == "a + b").Id;
            int validId = orchestrator.Mutants.Single(mutant => mutant.Mutation.OriginalNode.ToString() == "a.X + b.X").Id;

            IReadOnlyCollection<int> rolledBack = RollbackLoop.Run(content);

            rolledBack.ShouldBe(new[] { brokenId });
            rolledBack.ShouldNotContain(validId);
            Errors(content).ShouldBeEmpty();
        }

        /// <summary>
        /// When every mutant compiles, nothing is rolled back.
        /// </summary>
        [TestMethod]
        public void Run_EverythingCompiles_RollsBackNothing()
        {
            CompilationContent content = MutateIntoContent("class C { int M(int a, int b) { return a + b; } }", out _);

            RollbackLoop.Run(content).ShouldBeEmpty();
            Errors(content).ShouldBeEmpty();
        }

        /// <summary>
        /// An error that no mutant explains (an undefined name) cannot be fixed by rolling back, so it stops the
        /// generation instead of looping.
        /// </summary>
        [TestMethod]
        public void Run_ErrorUnrelatedToMutants_Throws()
        {
            CompilationContent content = MutateIntoContent(
                "class C { int M(int a, int b) { return a + b + undefinedName; } }", out _);

            Should.Throw<UnattributableCompileErrorsException>(() => RollbackLoop.Run(content));
        }

        private static CompilationContent MutateIntoContent(string source, out CsharpMutantOrchestrator orchestrator)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            SyntaxTree tree = CSharpSyntaxTree.ParseText(source, parseOptions);
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                new[] { tree, CSharpSyntaxTree.ParseText(new SwitchSource(1).Text, parseOptions) },
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            orchestrator = StrykerEngine.CreateOrchestrator(new[] { "Arithmetic", "Equality", "Logical", "Boolean" }, new SwitchSource(1), new BasicIdProvider());
            CompilationContent content = new CompilationContent(compilation);
            content.ReplaceSyntaxTree(tree, orchestrator.Mutate(tree, compilation.GetSemanticModel(tree)));
            return content;
        }

        private static IReadOnlyList<Diagnostic> Errors(CompilationContent content)
        {
            return content.Compilation.Emit(Stream.Null).Diagnostics
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .ToList();
        }
    }
}
