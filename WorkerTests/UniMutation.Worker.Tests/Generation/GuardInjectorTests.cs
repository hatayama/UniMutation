using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Configuration;
using Stryker.Core.Mutants;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class GuardInjectorTests
    {
        private const string Enter = "global::UniMutation.Generated.MutantSwitch.Enter();";
        private const string LoopTick = "global::UniMutation.Generated.MutantSwitch.LoopTick();";
        private static readonly string[] FirstFour = { "Arithmetic", "Equality", "Logical", "Boolean" };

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
        /// An expression-bodied method with a pending mutant becomes a block body that starts with Enter and still
        /// switches the mutant inside the expression.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedMethodWithPendingMutant_GetsABlockWithEnter()
        {
            CompilationUnitSyntax root = InjectAllPending();

            MethodDeclarationSyntax method = Method(root, "ExpressionBodied");
            method.Body.ShouldNotBeNull();
            method.ExpressionBody.ShouldBeNull();
            CountEnter(method).ShouldBe(1);
            method.Body!.ToString().ShouldContain("MutantSwitch.Is(");
        }

        /// <summary>
        /// An expression-bodied void method becomes a block with Enter and the expression as a statement, on the same line.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedVoidMethod_GetsABlockWithEnter()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { void F(int x) { } void M(int a, int b) => F(a + b); }", root => Method(root, "M"));

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An expression-bodied method that returns a value becomes a block with Enter that returns the expression.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedMethod_ReturnsTheExpression()
        {
            ExpressionBodyCase result = InjectExpressionBody("class C { int M(int a) => a + 1; }", root => Method(root, "M"));

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// A throw expression body becomes a throw statement, since "return throw" is not C#.
        /// </summary>
        [TestMethod]
        public void Inject_ThrowExpressionBody_BecomesAThrowStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int M(int a) => throw new System.ArgumentException((a + 1).ToString()); }", root => Method(root, "M"));

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An async method that returns a plain Task has nothing to return, so its awaited expression becomes a statement.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncTaskBody_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class C { Task X(int v) { return Task.CompletedTask; } async Task M(int a) => await X(a + 1); }",
                root => Method(root, "M"));

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An async method that returns a Task of a value returns its awaited expression.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncTaskOfTBody_Returns()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class C { Task<int> Y(int v) { return Task.FromResult(v); } async Task<int> M(int a) => await Y(a + 1); }",
                root => Method(root, "M"));

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// An async method that returns a ValueTask has nothing to return, as with a plain Task.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncValueTaskBody_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class C { ValueTask X(int v) { return default; } async ValueTask M(int a) => await X(a + 1); }",
                root => Method(root, "M"));

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An async void method has nothing to return.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncVoidBody_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class C { Task X(int v) { return Task.CompletedTask; } async void M(int a) => await X(a + 1); }",
                root => Method(root, "M"));

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An async method whose own task-like type has no type argument has nothing to return, whatever the type's name.
        /// Only the text is checked: compiling it would need the type's method builder.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncCustomTaskLikeBody_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class MyTask { } class C { Task X(int v) { return Task.CompletedTask; } async MyTask M(int a) => await X(a + 1); }",
                root => Method(root, "M"), false);

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An async method whose own task-like type has a type argument returns its awaited expression.
        /// Only the text is checked: compiling it would need the type's method builder.
        /// </summary>
        [TestMethod]
        public void Inject_AsyncCustomGenericTaskLikeBody_Returns()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "using System.Threading.Tasks; class MyTask<T> { } class C { Task<int> Y(int v) { return Task.FromResult(v); } async MyTask<int> M(int a) => await Y(a + 1); }",
                root => Method(root, "M"), false);

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// A method that returns by reference returns its ref expression.
        /// </summary>
        [TestMethod]
        public void Inject_RefReturnBody_ReturnsByRef()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int[] arr = new int[3]; ref int M(int i) => ref arr[i + 1]; }", root => Method(root, "M"));

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// An expression-bodied property becomes a property with a getter that starts with Enter.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedProperty_GetsAGetter()
        {
            ExpressionBodyCase result = InjectExpressionBody("class C { int a; int P => a + 1; }", root => Property(root, "P"));

            result.ShouldBecome("{ get { ENTER return EXPR; } }");
        }

        /// <summary>
        /// An expression-bodied indexer becomes an indexer with a getter that starts with Enter.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedIndexer_GetsAGetter()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int this[int i] => i + 1; }", root => root.DescendantNodes().OfType<IndexerDeclarationSyntax>().Single());

            result.ShouldBecome("{ get { ENTER return EXPR; } }");
        }

        /// <summary>
        /// An expression-bodied get accessor returns its expression; set, init, add and remove accessors run it as a
        /// statement.
        /// </summary>
        [TestMethod]
        [DataRow("class C { int f; int P { get => f + 1; set { f = value; } } }", "get", "{ ENTER return EXPR; }")]
        [DataRow("class C { int f; int P { get { return f; } set => f = value + 1; } }", "set", "{ ENTER EXPR; }")]
        [DataRow("class C { int f; int P { get { return f; } init => f = value + 1; } }", "init", "{ ENTER EXPR; }")]
        [DataRow("class C { int n; event System.Action E { add => n = n + 1; remove { n = 0; } } }", "add", "{ ENTER EXPR; }")]
        [DataRow("class C { int n; event System.Action E { add { n = 0; } remove => n = n - 1; } }", "remove", "{ ENTER EXPR; }")]
        public void Inject_ExpressionBodiedAccessors(string source, string keyword, string expected)
        {
            ExpressionBodyCase result = InjectExpressionBody(
                source, root => root.DescendantNodes().OfType<AccessorDeclarationSyntax>().Single(accessor => accessor.Keyword.Text == keyword));

            result.ShouldBecome(expected);
        }

        /// <summary>
        /// An expression-bodied operator returns its expression.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedOperator_Returns()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int v; C(int v) { this.v = v; } public static C operator +(C a, C b) => new C(a.v + b.v); }",
                root => root.DescendantNodes().OfType<OperatorDeclarationSyntax>().Single());

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// An expression-bodied conversion operator returns its expression.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedConversionOperator_Returns()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int v; public static implicit operator int(C c) => c.v + 1; }",
                root => root.DescendantNodes().OfType<ConversionOperatorDeclarationSyntax>().Single());

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// An expression-bodied instance constructor runs its expression as a statement.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedConstructor_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int v; C(int a) => v = a + 1; }", root => root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Single());

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An expression-bodied destructor runs its expression as a statement.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedDestructor_IsAStatement()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { static void F(int x) { } ~C() => F(1 + 2); }", root => root.DescendantNodes().OfType<DestructorDeclarationSyntax>().Single());

            result.ShouldBecome("{ ENTER EXPR; }");
        }

        /// <summary>
        /// An expression-bodied local function returns its expression.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedLocalFunction_Returns()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { int M(int a) { return L(a); int L(int x) => x + 1; } }",
                root => root.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Single());

            result.ShouldBecome("{ ENTER return EXPR; }");
        }

        /// <summary>
        /// An expression-bodied static constructor keeps its expression body and gets no Enter: a guard exception there
        /// would break the type's initialization for every later mutant.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodiedStaticConstructor_StaysWithoutEnter()
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C { static int s; static C() => s = 1 + 2; }", root => root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Single());

            result.After.ShouldBe(result.Before);
        }

        /// <summary>
        /// An expression-bodied member without a pending mutant is left as it is, even when another member of the file
        /// has one.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodyWithoutMutant_IsUnchanged()
        {
            ExpressionBodyCase result = InjectExpressionBody("class C { int M(int a) => a; int N(int b) => b + 1; }", root => Method(root, "M"));

            result.After.ShouldBe(result.Before);
        }

        /// <summary>
        /// A comment after the semicolon stays on the member's line, behind the new closing brace.
        /// </summary>
        [TestMethod]
        public void Inject_ExpressionBodyTrailingComment_StaysOnTheLine()
        {
            ExpressionBodyCase result = InjectExpressionBody("class C { int M(int a) => a + 1; // c\n}", root => Method(root, "M"));

            result.ShouldBecome("{ ENTER return EXPR; }");
            result.AfterRoot.Split('\n')[0].ShouldEndWith("} // c");
        }

        /// <summary>
        /// A body whose arrow starts the next line, or whose expression does, keeps every line where it was.
        /// </summary>
        [TestMethod]
        [DataRow("class C { int M(int a)\n    => a + 1;\n}")]
        [DataRow("class C { int M(int a) =>\n    a + 1;\n}")]
        public void Inject_ExpressionBodyOverTwoLines_KeepsTheLines(string source)
        {
            ExpressionBodyCase result = InjectExpressionBody(source, root => Method(root, "M"));

            CountEnter(result.AfterMember).ShouldBe(1);
            ((MethodDeclarationSyntax)result.AfterMember).Body!.Statements.Last().ToString().ShouldBe("return " + result.Expression + ";");
        }

        /// <summary>
        /// The directives in an expression body are kept when it becomes a block, those in front of the expression and
        /// those in front of the semicolon, and the written text compiles, whether the first branch is the one compiled
        /// or not.
        /// </summary>
        [TestMethod]
        [DataRow("NEVER")]
        [DataRow("!NEVER")]
        public void Inject_MethodBodyWithDirectivesBeforeTheSemicolon_KeepsTheDirectives(string condition)
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C\n{\n    int M(int a) =>\n#if " + condition + "\n        a + 1\n#else\n        a - 1\n#endif\n        ;\n}",
                root => Method(root, "M"));

            CountEnter(result.AfterMember).ShouldBe(1);
            ShouldKeepTheDirectives(result, condition);
        }

        /// <summary>
        /// The directives in the expression body of a property are kept when it becomes a getter.
        /// </summary>
        [TestMethod]
        [DataRow("NEVER")]
        [DataRow("!NEVER")]
        public void Inject_PropertyBodyWithDirectivesBeforeTheSemicolon_KeepsTheDirectives(string condition)
        {
            ExpressionBodyCase result = InjectExpressionBody(
                "class C\n{\n    int f;\n    int P =>\n#if " + condition + "\n        f + 1\n#else\n        f - 1\n#endif\n        ;\n}",
                root => Property(root, "P"));

            CountEnter(result.AfterMember).ShouldBe(1);
            ShouldKeepTheDirectives(result, condition);
        }

        /// <summary>
        /// An expression body that Stryker has already turned into a block, as it does for a compound assignment it
        /// mutates as a statement, gets exactly one Enter.
        /// </summary>
        [TestMethod]
        public void Inject_StrykerConvertedExpressionBody_GetsOneEnter()
        {
            const string Source = "class C { int f; int P { get => f; set => f += value; } }";
            SyntaxTree mutated = MutateWithTypes(Source, new[] { "Assignment" }, out CsharpMutantOrchestrator orchestrator);
            AccessorDeclarationSyntax before = Setter(mutated.GetRoot());
            before.Body.ShouldNotBeNull("Stryker no longer turns the mutated setter into a block; pick another fragment");

            SyntaxNode root = GuardInjector.Inject(mutated, orchestrator.Mutants.Select(mutant => mutant.Id).ToHashSet(), new SwitchSource(1)).GetRoot();

            CountEnter(Setter(root)).ShouldBe(1);
            TestCompilation.Errors(root.ToFullString(), new SwitchSource(1).Text).ShouldBeEmpty();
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

            TestCompilation.Errors(root.ToFullString(), new SwitchSource(1).Text).ShouldBeEmpty();
        }

        /// <summary>
        /// A file with no pending mutant is returned untouched, as the same tree object.
        /// </summary>
        [TestMethod]
        public void Inject_NoPendingMutantInFile_ReturnsTheSameTree()
        {
            SyntaxTree mutated = Mutate(Source, out _);

            SyntaxTree result = GuardInjector.Inject(mutated, new HashSet<int>(), new SwitchSource(1));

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

            CompilationUnitSyntax root = (CompilationUnitSyntax)GuardInjector.Inject(mutated, pending, new SwitchSource(1)).GetRoot();

            CountEnter(Method(root, "WithMutant")).ShouldBe(0);
            Body(root, "Loops").Statements.First().ToString().ShouldBe(Enter);
        }

        // Mutates the source with the first four mutator types, checks that the member is still expression-bodied before
        // the guards go in, and injects them with every mutant pending. The output must compile with the switch, unless
        // compile is false, and keep every line where it was.
        private static ExpressionBodyCase InjectExpressionBody(string source, System.Func<CompilationUnitSyntax, SyntaxNode> find, bool compile = true)
        {
            SyntaxTree mutated = MutateWithTypes(source, FirstFour, out CsharpMutantOrchestrator orchestrator);
            SyntaxNode before = find((CompilationUnitSyntax)mutated.GetRoot());
            ArrowExpressionClauseSyntax? arrow = before.ChildNodes().OfType<ArrowExpressionClauseSyntax>().SingleOrDefault();
            arrow.ShouldNotBeNull("Stryker turned the member into a block before the guards; pick a fragment it leaves alone");

            CompilationUnitSyntax root =
                (CompilationUnitSyntax)GuardInjector.Inject(mutated, orchestrator.Mutants.Select(mutant => mutant.Id).ToHashSet(), new SwitchSource(1)).GetRoot();

            string beforeRoot = mutated.GetRoot().ToFullString();
            string afterRoot = root.ToFullString();
            afterRoot.Split('\n').Length.ShouldBe(beforeRoot.Split('\n').Length);
            if (compile)
            {
                TestCompilation.Errors(DirectiveResolver.Write(root), new SwitchSource(1).Text).ShouldBeEmpty();
            }

            return new ExpressionBodyCase(before.ToString(), arrow!.ToString() + ";", arrow.Expression.ToString(), find(root), beforeRoot, afterRoot);
        }

        // The guards neither drop nor add a directive of the mutated tree.
        private static void ShouldKeepTheDirectives(ExpressionBodyCase result, string condition)
        {
            foreach (string directive in new[] { "#if " + condition + "\n", "#else\n", "#endif\n" })
            {
                int before = result.BeforeRoot.Split(directive).Length - 1;
                (result.AfterRoot.Split(directive).Length - 1).ShouldBe(before, directive + " in:\n" + result.AfterRoot);
                before.ShouldBeGreaterThan(0);
            }
        }

        private static AccessorDeclarationSyntax Setter(SyntaxNode root)
        {
            return root.DescendantNodes().OfType<AccessorDeclarationSyntax>().Single(accessor => accessor.Keyword.Text == "set");
        }

        private static CompilationUnitSyntax InjectAllPending()
        {
            SyntaxTree mutated = Mutate(Source, out CsharpMutantOrchestrator orchestrator);
            HashSet<int> pending = orchestrator.Mutants.Select(mutant => mutant.Id).ToHashSet();
            return (CompilationUnitSyntax)GuardInjector.Inject(mutated, pending, new SwitchSource(1)).GetRoot();
        }

        private static SyntaxTree Mutate(string source, out CsharpMutantOrchestrator orchestrator)
        {
            return MutateWithTypes(source, FirstFour, out orchestrator);
        }

        private static SyntaxTree MutateWithTypes(string source, string[] types, out CsharpMutantOrchestrator orchestrator)
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp9));
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                new[] { tree },
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            orchestrator = StrykerEngine.CreateOrchestrator(types, new SwitchSource(1), new BasicIdProvider());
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

        // A member before and after the guards go in. Before is the member's text, Arrow its "=> expression;" and
        // Expression the expression alone.
        private sealed class ExpressionBodyCase
        {
            public ExpressionBodyCase(string before, string arrow, string expression, SyntaxNode afterMember, string beforeRoot, string afterRoot)
            {
                Before = before;
                Arrow = arrow;
                Expression = expression;
                AfterMember = afterMember;
                After = afterMember.ToString();
                BeforeRoot = beforeRoot;
                AfterRoot = afterRoot;
            }

            public string Before { get; }

            public string Arrow { get; }

            public string Expression { get; }

            public SyntaxNode AfterMember { get; }

            public string After { get; }

            public string BeforeRoot { get; }

            public string AfterRoot { get; }

            // The member must read as before with its "=> expression;" replaced by the template, where ENTER stands for
            // the guard and EXPR for the expression.
            public void ShouldBecome(string template)
            {
                Before.ShouldContain(Arrow);
                After.ShouldBe(Before.Replace(Arrow, template.Replace("ENTER", Enter).Replace("EXPR", Expression)));
            }
        }
    }
}
