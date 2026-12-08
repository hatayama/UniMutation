using System;
using System.Collections.Generic;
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
    public class StrykerEngineTests
    {
        private static readonly string[] FirstFourMutators = { "Arithmetic", "Equality", "Logical", "Boolean" };

        /// <summary>
        /// Only the requested mutator types produce mutants; bitwise and unary operators are left alone.
        /// </summary>
        [TestMethod]
        public void Mutate_KeepsOnlyRequestedTypes()
        {
            const string Source = @"
class C
{
    int Arithmetic(int a, int b) { return a + b; }
    int Bitwise(int a, int b) { return a & b; }
    int Unary(int x) { return -x; }
    bool Not(bool x) { return !x; }
    bool Literal() { return true; }
    bool Less(int a, int b) { return a < b; }
    bool And(bool a, bool b) { return a && b; }
}";

            IReadOnlyCollection<Mutator> types = MutateAndGetTypes(Source, FirstFourMutators);

            types.ShouldBe(new[] { Mutator.Arithmetic, Mutator.Boolean, Mutator.Equality, Mutator.Logical }, ignoreOrder: true);
        }

        /// <summary>
        /// A subset of the allowed types narrows the mutants to that subset.
        /// </summary>
        [TestMethod]
        public void Mutate_SubsetOfTypes_KeepsOnlyThatSubset()
        {
            const string Source = "class C { bool M(int a, int b) { return a + b > 0 && true; } }";

            IReadOnlyCollection<Mutator> types = MutateAndGetTypes(Source, new[] { "Equality" });

            types.ShouldBe(new[] { Mutator.Equality });
        }

        /// <summary>
        /// The mutated code calls the generated switch, and compiles together with it, including the MutantContext
        /// wrapper Stryker places around property initializers.
        /// </summary>
        [TestMethod]
        public void Mutate_OutputCompilesWithTheSwitch()
        {
            const string Source = @"
class C
{
    static int S { get; } = 1 + 2;
    int P { get; } = 3 + 4;
    int M(int a, int b) { return a + b; }
}";

            SyntaxTree mutated = Mutate(Source, FirstFourMutators, out _);

            string text = mutated.ToString();
            text.ShouldContain("global::UniMutation.Generated.MutantSwitch.Is(");
            text.ShouldContain("UniMutation.Generated.MutantContext.TrackValue(");
            TestCompilation.Errors(text, new SwitchSource(1).Text).ShouldBeEmpty();
            CompileTrees(mutated).ShouldBeEmpty();
        }

        /// <summary>
        /// Each mutator type added after the first four produces mutants of that type alone when it is the only one
        /// requested, and the mutated code compiles with the switch, as text and as the trees the rollback works on.
        /// </summary>
        [TestMethod]
        [DataRow("Bitwise", "class C { int M(int a, int b) { return a & b; } }")]
        [DataRow("Assignment", "class C { void M(ref int a) { a += 2; } }")]
        [DataRow("Unary", "class C { int M(int a) { return -a; } }")]
        [DataRow("Update", "class C { void M(ref int a) { a++; } }")]
        [DataRow("String", "class C { string M() { return \"x\"; } }")]
        [DataRow("NullCoalescing", "class C { string M(string a) { return a ?? \"b\"; } }")]
        [DataRow("Conditional", "class C { int M(bool c) { return c ? 1 : 2; } }")]
        [DataRow("Checked", "class C { int M(int a) { return checked(a + 1); } }")]
        [DataRow("Linq", "using System.Linq; class C { int M(int[] a) { return a.First(); } }")]
        [DataRow("Initializer", "class C { int[] M() { int[] a = { 1, 2 }; return a; } }")]
        [DataRow("Statement", "class C { void M(System.Collections.Generic.List<int> l) { l.Add(1); } }")]
        [DataRow("Block", "class C { int M(int a) { if (a > 0) { return 1; } return 0; } }")]
        [DataRow("Math", "using static System.Math; class C { double M(double a) { return Floor(a); } }")]
        [DataRow("Math", "using System; class C { double M(double a) { return Math.Floor(a); } }")]
        [DataRow("Math", "class C { double M(double a) { return System.Math.Floor(a); } }")]
        [DataRow("StringMethod", "class C { string M(string a) { return a.ToUpper(); } }")]
        public void Mutate_EachNewType_ProducesOnlyThatTypeAndCompiles(string type, string source)
        {
            SyntaxTree mutated = Mutate(source, new[] { type }, out CsharpMutantOrchestrator orchestrator);

            orchestrator.Mutants.Select(mutant => mutant.Mutation.Type.ToString()).Distinct().ShouldBe(new[] { type });
            TestCompilation.Errors(mutated.ToString(), new SwitchSource(1).Text).ShouldBeEmpty();
            CompileTrees(mutated).ShouldBeEmpty();
        }

        /// <summary>
        /// No mutator types is a caller error.
        /// </summary>
        [TestMethod]
        public void CreateOrchestrator_NoTypes_Throws()
        {
            Should.Throw<ArgumentException>(() => StrykerEngine.CreateOrchestrator(Array.Empty<string>(), new SwitchSource(1), new BasicIdProvider()));
        }

        /// <summary>
        /// A name that is not a Stryker mutator is a caller error.
        /// </summary>
        [TestMethod]
        public void CreateOrchestrator_UnknownType_Throws()
        {
            Should.Throw<ArgumentException>(() => StrykerEngine.CreateOrchestrator(new[] { "Arithmetic", "NoSuchMutator" }, new SwitchSource(1), new BasicIdProvider()));
        }

        /// <summary>
        /// A real Stryker mutator that was not ported, such as the regex mutator, is a caller error, not silently ignored.
        /// </summary>
        [TestMethod]
        public void CreateOrchestrator_UnsupportedType_Throws()
        {
            Should.Throw<ArgumentException>(() => StrykerEngine.CreateOrchestrator(new[] { "Regex" }, new SwitchSource(1), new BasicIdProvider()));
        }

        private static IReadOnlyCollection<Mutator> MutateAndGetTypes(string source, string[] mutatorTypes)
        {
            Mutate(source, mutatorTypes, out CsharpMutantOrchestrator orchestrator);
            return orchestrator.Mutants.Select(mutant => mutant.Mutation.Type).Distinct().ToList();
        }

        private static SyntaxTree Mutate(string source, string[] mutatorTypes, out CsharpMutantOrchestrator orchestrator)
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp9));
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                new[] { tree },
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            orchestrator = StrykerEngine.CreateOrchestrator(mutatorTypes, new SwitchSource(1), new BasicIdProvider());
            return orchestrator.Mutate(tree, compilation.GetSemanticModel(tree));
        }

        // Compiles the mutated tree object itself, not its text, because the rollback works on these trees in memory.
        private static IReadOnlyList<Diagnostic> CompileTrees(SyntaxTree mutated)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                new[] { mutated, CSharpSyntaxTree.ParseText(new SwitchSource(1).Text, parseOptions) },
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            return compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }
    }
}
