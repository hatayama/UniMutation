using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Core.Mutants;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class GuardInjectorTests
    {
        private const string Enter = "global::UniMutation.Generated.MutantSwitch.Enter();";
        private const string LoopTick = "global::UniMutation.Generated.MutantSwitch.LoopTick();";

        private const string Source = @"using System.Collections.Generic;
class C
{
    static int counter;
    static int Field = Compute(() => { int s = 0; for (int i = 0; i < 3; i++) { s += i; } return s; });
    static int Property { get; } = Compute(() => { int s = 0; while (s < 3) { s += 1; } return s; });

    static C()
    {
        counter = 1 + 2;
        while (counter < 10) { counter++; }
    }

    static int Compute(System.Func<int> f) { return f(); }

    int WithMutant(int a, int b)
    {
        return a + b;
    }

    int WithoutMutant(int a)
    {
        return a;
    }

    int ExpressionBodied(int a, int b) => a * b;

    int field;

    C(int start)
    {
        field = start + 1;
    }

    ~C()
    {
        counter = counter - 1;
    }

    int Accessor
    {
        get { return field * 2; }
    }

    static int LoopingProperty
    {
        get
        {
            int s = 0;
            while (s < 3) { s++; }
            return s;
        }
    }

    public static C operator +(C left, C right)
    {
        return new C(left.field - right.field);
    }

    public static explicit operator int(C value)
    {
        return value.field + 1;
    }

    int WithLocalFunction(int a)
    {
        return Local(a);

        int Local(int x)
        {
            return x - 1;
        }
    }

    int Loops(List<int> items, (int, int)[] pairs)
    {
        int n = 0;
        for (int i = 0; i < 3; i++) n++;
        foreach (int item in items) { n++; }
        foreach ((int x, int y) in pairs) n++;
        while (n > 100) n--;
        do { n--; } while (n > 50);
        return n;
    }
}";

        /// <summary>
        /// A block-bodied method that contains a pending mutant starts with exactly one Enter guard.
        /// </summary>
        [TestMethod]
        public void Inject_MethodWithPendingMutant_StartsWithEnter()
        {
            CompilationUnitSyntax root = InjectAllPending();

            Body(root, "WithMutant").Statements.First().ToString().ShouldBe(Enter);
            CountEnter(Method(root, "WithMutant")).ShouldBe(1);
        }

        /// <summary>
        /// Every other kind of member with a block body and a pending mutant also starts with exactly one Enter: instance
        /// constructors, destructors, accessors, operators, conversion operators and local functions.
        /// </summary>
        [TestMethod]
        [DataRow("constructor")]
        [DataRow("destructor")]
        [DataRow("accessor")]
        [DataRow("operator")]
        [DataRow("conversion")]
        [DataRow("local function")]
        public void Inject_OtherMembersWithPendingMutant_StartWithEnter(string member)
        {
            CompilationUnitSyntax root = InjectAllPending();

            BlockSyntax body = MemberBody(root, member);
            body.Statements.First().ToString().ShouldBe(Enter);
            body.Statements.Count(statement => statement.ToString() == Enter).ShouldBe(1);
        }

        /// <summary>
        /// A method without pending mutants in the same file gets no Enter guard.
        /// </summary>
        [TestMethod]
        public void Inject_MethodWithoutPendingMutant_HasNoEnter()
        {
            CompilationUnitSyntax root = InjectAllPending();

            CountEnter(Method(root, "WithoutMutant")).ShouldBe(0);
        }

        /// <summary>
        /// A static constructor never gets Enter, even with a pending mutant, because a guard exception there would
        /// break the type's initialization for every later mutant.
        /// </summary>
        [TestMethod]
        public void Inject_StaticConstructor_HasNoEnter()
        {
            CompilationUnitSyntax root = InjectAllPending();

            CountEnter(StaticConstructor(root)).ShouldBe(0);
        }

        /// <summary>
        /// An expression-bodied method with a pending mutant keeps its expression body (Stryker switches the mutant
        /// inside the expression) and gets no Enter, since there is no block to put it in.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedMethodWithPendingMutant_StaysExpressionBodiedWithoutEnter()
        {
            CompilationUnitSyntax root = InjectAllPending();

            MethodDeclarationSyntax method = Method(root, "ExpressionBodied");
            method.ExpressionBody.ShouldNotBeNull();
            method.ExpressionBody!.ToString().ShouldContain("MutantSwitch.Is(");
            CountEnter(method).ShouldBe(0);
        }

        /// <summary>
        /// Every for, foreach, deconstructing foreach, while and do loop body starts with LoopTick, and a single
        /// statement body is wrapped in a block for it.
        /// </summary>
        [TestMethod]
        public void Inject_Loops_StartWithLoopTick()
        {
            CompilationUnitSyntax root = InjectAllPending();

            List<StatementSyntax> bodies = Method(root, "Loops").DescendantNodes()
                .Select(LoopBody)
                .OfType<StatementSyntax>()
                .ToList();
            bodies.Count.ShouldBe(5);
            foreach (StatementSyntax body in bodies)
            {
                BlockSyntax block = body.ShouldBeOfType<BlockSyntax>();
                block.Statements.First().ToString().ShouldBe(LoopTick);
            }
        }

        /// <summary>
        /// Loops that run during type initialization (in the static constructor and in static field and property
        /// initializers) get no LoopTick.
        /// </summary>
        [TestMethod]
        public void Inject_LoopsRunDuringTypeInitialization_HaveNoLoopTick()
        {
            CompilationUnitSyntax root = InjectAllPending();

            CountLoopTick(StaticConstructor(root)).ShouldBe(0);
            CountLoopTick(root.DescendantNodes().OfType<FieldDeclarationSyntax>().Single(field => field.ToString().Contains("Field"))).ShouldBe(0);
            CountLoopTick(Property(root, "Property")).ShouldBe(0);
        }

        /// <summary>
        /// A loop in a static property's accessor runs on every call, not during type initialization, so it gets
        /// LoopTick like any other loop.
        /// </summary>
        [TestMethod]
        public void Inject_LoopInStaticPropertyAccessor_HasLoopTick()
        {
            CompilationUnitSyntax root = InjectAllPending();

            PropertyDeclarationSyntax property = Property(root, "LoopingProperty");
            WhileStatementSyntax loop = property.DescendantNodes().OfType<WhileStatementSyntax>().Single();
            loop.Statement.ShouldBeOfType<BlockSyntax>().Statements.First().ToString().ShouldBe(LoopTick);
        }

        /// <summary>
        /// The guarded code compiles together with the generated switch.
        /// </summary>
        [TestMethod]
        public void Inject_Output_CompilesWithTheSwitch()
        {
            CompilationUnitSyntax root = InjectAllPending();

            TestCompilation.Errors(root.ToFullString(), SwitchSource.Text).ShouldBeEmpty();
        }

        /// <summary>
        /// A file with no pending mutant is returned untouched, as the same tree object.
        /// </summary>
        [TestMethod]
        public void Inject_NoPendingMutantInFile_ReturnsTheSameTree()
        {
            SyntaxTree mutated = Mutate(Source, out _);

            SyntaxTree result = GuardInjector.Inject(mutated, new HashSet<int>());

            result.ShouldBeSameAs(mutated);
        }

        /// <summary>
        /// Only pending mutants count: a method whose only mutant is not pending gets no Enter.
        /// </summary>
        [TestMethod]
        public void Inject_MethodWhoseMutantIsNotPending_HasNoEnter()
        {
            SyntaxTree mutated = Mutate(Source, out CsharpMutantOrchestrator orchestrator);
            HashSet<int> pending = orchestrator.Mutants
                .Where(mutant => mutant.Mutation.OriginalNode.ToString() != "a + b")
                .Select(mutant => mutant.Id)
                .ToHashSet();

            CompilationUnitSyntax root = (CompilationUnitSyntax)GuardInjector.Inject(mutated, pending).GetRoot();

            CountEnter(Method(root, "WithMutant")).ShouldBe(0);
            Body(root, "Loops").Statements.First().ToString().ShouldBe(Enter);
        }

        private static CompilationUnitSyntax InjectAllPending()
        {
            SyntaxTree mutated = Mutate(Source, out CsharpMutantOrchestrator orchestrator);
            HashSet<int> pending = orchestrator.Mutants.Select(mutant => mutant.Id).ToHashSet();
            return (CompilationUnitSyntax)GuardInjector.Inject(mutated, pending).GetRoot();
        }

        private static SyntaxTree Mutate(string source, out CsharpMutantOrchestrator orchestrator)
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp9));
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                new[] { tree },
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            orchestrator = StrykerEngine.CreateOrchestrator(new[] { "Arithmetic", "Equality", "Logical", "Boolean" });
            return orchestrator.Mutate(tree, compilation.GetSemanticModel(tree));
        }

        private static MethodDeclarationSyntax Method(CompilationUnitSyntax root, string name)
        {
            return root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(method => method.Identifier.Text == name);
        }

        private static BlockSyntax Body(CompilationUnitSyntax root, string name)
        {
            return Method(root, name).Body!;
        }

        private static PropertyDeclarationSyntax Property(CompilationUnitSyntax root, string name)
        {
            return root.DescendantNodes().OfType<PropertyDeclarationSyntax>().Single(property => property.Identifier.Text == name);
        }

        private static BlockSyntax MemberBody(CompilationUnitSyntax root, string member)
        {
            IEnumerable<SyntaxNode> nodes = root.DescendantNodes();
            switch (member)
            {
                case "constructor":
                    return nodes.OfType<ConstructorDeclarationSyntax>()
                        .Single(constructor => !constructor.Modifiers.Any(SyntaxKind.StaticKeyword)).Body!;
                case "destructor":
                    return nodes.OfType<DestructorDeclarationSyntax>().Single().Body!;
                case "accessor":
                    return Property(root, "Accessor").DescendantNodes().OfType<AccessorDeclarationSyntax>().Single().Body!;
                case "operator":
                    return nodes.OfType<OperatorDeclarationSyntax>().Single().Body!;
                case "conversion":
                    return nodes.OfType<ConversionOperatorDeclarationSyntax>().Single().Body!;
                case "local function":
                    return nodes.OfType<LocalFunctionStatementSyntax>().Single().Body!;
                default:
                    throw new System.ArgumentException("Unknown member: " + member);
            }
        }

        private static ConstructorDeclarationSyntax StaticConstructor(CompilationUnitSyntax root)
        {
            return root.DescendantNodes().OfType<ConstructorDeclarationSyntax>()
                .Single(constructor => constructor.Modifiers.Any(SyntaxKind.StaticKeyword));
        }

        private static StatementSyntax? LoopBody(SyntaxNode node)
        {
            switch (node)
            {
                case ForStatementSyntax loop:
                    return loop.Statement;
                case CommonForEachStatementSyntax loop:
                    return loop.Statement;
                case WhileStatementSyntax loop:
                    return loop.Statement;
                case DoStatementSyntax loop:
                    return loop.Statement;
                default:
                    return null;
            }
        }

        private static int CountEnter(SyntaxNode node)
        {
            return node.DescendantNodes().OfType<ExpressionStatementSyntax>().Count(statement => statement.ToString() == Enter);
        }

        private static int CountLoopTick(SyntaxNode node)
        {
            return node.DescendantNodes().OfType<ExpressionStatementSyntax>().Count(statement => statement.ToString() == LoopTick);
        }
    }
}
