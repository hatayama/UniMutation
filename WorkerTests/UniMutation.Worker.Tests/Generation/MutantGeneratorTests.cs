using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Abstractions;
using Stryker.Core.Mutants;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class MutantGeneratorTests
    {
        private string projectRoot = "";
        private string targetDirectory = "";

        [TestInitialize]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            targetDirectory = Path.Combine(projectRoot, "Assets", "Target");
            Directory.CreateDirectory(targetDirectory);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
        }

        /// <summary>
        /// A source that does not compile before mutation is rejected, since mutants of broken code mean nothing.
        /// </summary>
        [TestMethod]
        public void Generate_OriginalDoesNotCompile_Throws()
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { int M() { return missing + 1; } }"));

            Should.Throw<OriginalDoesNotCompileException>(() => MutantGenerator.Generate(request));
        }

        /// <summary>
        /// Constants and attribute arguments must stay compile-time constants, so they get no mutants.
        /// </summary>
        [TestMethod]
        public void Generate_ConstAndAttributeArgument_HaveNoMutants()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
[System.Obsolete(""a"" + ""b"", 1 > 0)]
class A
{
    const int Limit = 1 + 2;
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldBeEmpty();
        }

        /// <summary>
        /// A mutant in a static readonly field initializer is evaluated only once per domain, so switching it on later
        /// has no effect; it is Ignored instead of reported as a false survivor.
        /// </summary>
        [TestMethod]
        public void Generate_StaticReadonlyInitializer_IsIgnored()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    static readonly int Limit = 1 + 2;
    int M(int a) { return a + Limit; }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            MutantRecord limit = result.Mutants.Single(mutant => mutant.OriginalText == "1 + 2");
            limit.Status.ShouldBe("Ignored");
            limit.StatusReason.ShouldBe("static context: evaluated once");
            result.Mutants.Single(mutant => mutant.OriginalText == "a + Limit").Status.ShouldBe("Pending");
        }

        /// <summary>
        /// A static property with an initializer does not stop the generation: the call that wraps the initializer reads
        /// back as the same code, or is taken out again where the type of the initializer comes only from the property.
        /// </summary>
        [TestMethod]
        [DataRow("int[]", "System.Array.Empty<int>()")]
        [DataRow("int", "1 + System.Environment.TickCount")]
        [DataRow("System.Collections.Generic.List<int>", "new()")]
        [DataRow("string", "null")]
        [DataRow("byte", "1")]
        public void Generate_StaticPropertyInitializer_IsGenerated(string type, string initializer)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    static " + type + @" Value { get; set; } = " + initializer + @";
    int M(int a) { return a + 1; }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Single(mutant => mutant.OriginalText == "a + 1").Status.ShouldBe("Pending");
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
        }

        /// <summary>
        /// A mutant that does not compile is rolled back and reported as CompileError, and the generated sources
        /// compile with the switch.
        /// </summary>
        [TestMethod]
        public void Generate_MutantThatDoesNotCompile_IsCompileErrorAndOutputCompiles()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
struct V
{
    public int X;
    public static V operator +(V a, V b) { return new V { X = a.X + b.X }; }
}
class A
{
    V Add(V a, V b) { return a + b; }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            MutantRecord broken = result.Mutants.Single(mutant => mutant.OriginalText == "a + b");
            broken.Status.ShouldBe("CompileError");
            broken.StatusReason.ShouldBe("rolled back: does not compile");
            result.Mutants.Single(mutant => mutant.OriginalText == "a.X + b.X").Status.ShouldBe("Pending");
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
        }

        /// <summary>
        /// Directives in front of the first statement of a guarded body or loop are resolved and the comments stay where
        /// they are, so the generated text, parsed again the way Unity reads it, still compiles.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesBeforeFirstStatement_GeneratedTextCompiles()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
        #region body
        // first comment
        int n = a + 1;
        #endregion
        while (n > 10)
        {
#if FEATURE
            n = n - 2;
#endif
            n--;
        }

        for (int i = 0; i < 3; i++)
#if FEATURE
            n++;
#else
            n--;
#endif
        return n;
    }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
            string text = result.ModifiedFiles.Single().NewText;
            CountOf(text, "#region body").ShouldBe(0);
            CountOf(text, "#if FEATURE").ShouldBe(0);
            CountOf(text, "// first comment").ShouldBe(1);
        }

        /// <summary>
        /// A mutated operator right before a unary operator must not merge with it when written as text: "a+-b"
        /// mutated to subtraction must read back as a - (-b), not as a decrement or a syntax error. Both the generated
        /// source and the recorded replacement are checked.
        /// </summary>
        [TestMethod]
        [DataRow("a+-b", "a - -b")]
        [DataRow("a-+b", "a + +b")]
        [DataRow("a-++b", "a + ++b")]
        [DataRow("a+--b", "a - --b")]
        public void Generate_OperatorBeforeUnaryOperator_KeepsTokensApart(string original, string expected)
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { int M(int a, int b) { return " + original + "; } }"));

            GenerationResult result = MutantGenerator.Generate(request);

            MutantRecord mutant = result.Mutants.Single(record => record.OriginalText == original);
            ExpressionSyntax expectedExpression = SyntaxFactory.ParseExpression(expected);
            SyntaxFactory.AreEquivalent(SyntaxFactory.ParseExpression(mutant.Replacement), expectedExpression, false)
                .ShouldBeTrue(mutant.Replacement);
            string text = result.ModifiedFiles.Single().NewText;
            ConditionalExpressionSyntax placed = CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes()
                .OfType<ConditionalExpressionSyntax>()
                .Single(conditional => conditional.Condition.ToString().EndsWith("Is(" + mutant.Id + ")"));
            SyntaxFactory.AreEquivalent(placed.WhenTrue, expectedExpression, false).ShouldBeTrue(placed.WhenTrue.ToString());
            TestCompilation.Errors(text, result.Switches.Single().Text).ShouldBeEmpty();
        }

        /// <summary>
        /// A mutated operator that binds differently from the original keeps the operands it had: the operand that
        /// would otherwise be read with the new operator's precedence is put in parentheses, both in the recorded
        /// replacement and in the generated source, so the text means the recorded mutant. Operands that bind tighter
        /// than the new operator get no parentheses. A new operator that binds looser than the one around it is put in
        /// parentheses itself.
        /// </summary>
        [TestMethod]
        [DataRow("a || b || c", "a || b || c", "(a || b) && c")]
        [DataRow("a || b && c", "a || b && c", "a && (b && c)")]
        [DataRow("a ^ b ^ c", "a ^ b ^ c", "(a ^ b) == c")]
        [DataRow("a ^ b & c", "a ^ b & c", "a == (b & c)")]
        [DataRow("a && b || c", "a && b || c", "a && b && c")]
        [DataRow("a && b && c", "a && b && c", "a && b || c")]
        [DataRow("a && b && c", "a && b", "(a || b)")]
        [DataRow("a || b && c", "b && c", "(b || c)")]
        public void Generate_OperandBindingLooserThanNewOperator_IsParenthesized(string source, string original, string replacement)
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { bool M(bool a, bool b, bool c) { return " + source + "; } }"));

            GenerationResult result = MutantGenerator.Generate(request);

            MutantRecord mutant = result.Mutants.Single(record => record.OriginalText == original && record.Replacement == replacement);
            string text = result.ModifiedFiles.Single().NewText;
            ConditionalExpressionSyntax placed = CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes()
                .OfType<ConditionalExpressionSyntax>()
                .Single(conditional => conditional.Condition.ToString().EndsWith("Is(" + mutant.Id + ")"));
            SyntaxFactory.AreEquivalent(placed.WhenTrue, SyntaxFactory.ParseExpression(replacement), false)
                .ShouldBeTrue(placed.WhenTrue.ToString());
            TestCompilation.Errors(text, result.Switches.Single().Text).ShouldBeEmpty();
        }

        /// <summary>
        /// The parser keeps the statements of a method body made of one long statement as a list, while a rewritten
        /// body keeps the statement itself. Both are the same code, so the generated text still counts as reading back
        /// as the mutated code.
        /// </summary>
        [TestMethod]
        public void Generate_MethodBodyOfOneLongStatement_ReadsBack()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a) { return a + 1; }

    void N(bool given, string name)
    {
        if (given)
        {
            throw new System.ArgumentException(name + "" is given more than once."");
        }
    }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.Replacement == "a - 1");
        }

        /// <summary>
        /// The parts of an interpolated string inside a mutation touch by design; separating tokens must not put a space
        /// into the string.
        /// </summary>
        [TestMethod]
        public void Generate_InterpolatedStringInsideMutation_KeepsItsText()
        {
            const string Interpolated = "$\"x{a}y{a:D2}\"";
            PrepareRequest request = Request(WriteSource("A.cs", "class A { bool M(string s, int a) { return s == " + Interpolated + "; } }"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.Replacement == "s != " + Interpolated);
            CountOf(result.ModifiedFiles.Single().NewText, Interpolated).ShouldBe(2);
        }

        /// <summary>
        /// Each record says what kind of code it mutates, so that the report can tell the tests that failed only because a
        /// precondition broke from the others.
        /// </summary>
        [TestMethod]
        public void Generate_Records_TellTheKindOfCode()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
        System.Diagnostics.Debug.Assert(a >= 0);
        return a + 1;
    }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Where(mutant => mutant.OriginalText == "a >= 0").Select(mutant => mutant.Kind).Distinct()
                .ShouldBe(new[] { MutantKind.Precondition });
            result.Mutants.Single(mutant => mutant.OriginalText == "a + 1").Kind.ShouldBe(MutantKind.Other);
        }

        /// <summary>
        /// Each record's position cuts exactly its original text out of the original file, across several files and
        /// lines, with tabs and a byte order mark.
        /// </summary>
        [TestMethod]
        public void Generate_RecordPositions_MatchTheOriginalText()
        {
            string first = WriteSource("A.cs", "class A\n{\n\tbool M(int a, int b)\n\t{\n\t\treturn a < b && b >= 0 || true;\n\t}\n}\n", true);
            string second = WriteSource("B.cs", "class B\n{\n    int N(int a) { return a * 2 - 1; }\n}\n");

            GenerationResult result = MutantGenerator.Generate(Request(first, second));

            result.Mutants.Count.ShouldBeGreaterThan(5);
            foreach (MutantRecord mutant in result.Mutants)
            {
                Slice(mutant).ShouldBe(mutant.OriginalText, "mutant " + mutant.Id);
                mutant.RelativePath.ShouldBe("Assets/Target/" + Path.GetFileName(mutant.FilePath));
            }
        }

        /// <summary>
        /// Generating twice from the same input gives the same ids, positions and generated text.
        /// </summary>
        [TestMethod]
        public void Generate_SameInputTwice_IsDeterministic()
        {
            PrepareRequest request = Request(
                WriteSource("B.cs", "class B { int N(int a) { return a * 2 - 1; } }"),
                WriteSource("A.cs", "class A { bool M(int a, int b) { return a < b && true; } }"));

            GenerationResult first = MutantGenerator.Generate(request);
            GenerationResult second = MutantGenerator.Generate(request);

            second.Mutants.ShouldBeEquivalentTo(first.Mutants);
            second.ModifiedFiles.Select(file => file.NewText).ShouldBe(first.ModifiedFiles.Select(file => file.NewText));
        }

        /// <summary>
        /// Ids are given in ordinal order of the file paths, whatever order the request lists them in.
        /// </summary>
        [TestMethod]
        public void Generate_IdsFollowOrdinalFileOrder()
        {
            PrepareRequest request = Request(
                WriteSource("B.cs", "class B { int N(int a) { return a * 2; } }"),
                WriteSource("A.cs", "class A { int M(int a) { return a + 1; } }"));

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.Id).ShouldBe(Enumerable.Range(0, result.Mutants.Count));
            result.Mutants.First().RelativePath.ShouldBe("Assets/Target/A.cs");
            result.Mutants.Last().RelativePath.ShouldBe("Assets/Target/B.cs");
        }

        /// <summary>
        /// Only files that gained mutants are reported as modified, each with the hash of its original bytes, and the
        /// switch goes next to the asmdef.
        /// </summary>
        [TestMethod]
        public void Generate_ReportsModifiedFilesAndSwitchPath()
        {
            string mutated = WriteSource("A.cs", "class A { int M(int a) { return a + 1; } }");
            string untouched = WriteSource("B.cs", "class B { void N() { } }");

            GenerationResult result = MutantGenerator.Generate(Request(mutated, untouched));

            result.ModifiedFiles.Select(file => file.Path).ShouldBe(new[] { mutated });
            result.ModifiedFiles.Single().OriginalSha256.ShouldBe(Sha256Hex(File.ReadAllBytes(mutated)));
            result.ModifiedFiles.Single().NewText.ShouldContain("global::UniMutation.Generated.MutantSwitch.Enter();");
            result.Switches.Single().Path.ShouldBe(Path.Combine(targetDirectory, SwitchSource.FileName));
            result.Switches.Single().Text.ShouldBe(new SwitchSource(1).Text);
        }

        /// <summary>
        /// Defines from the request decide which conditional code is mutated.
        /// </summary>
        [TestMethod]
        public void Generate_UsesRequestDefines()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
#if FEATURE
    int M(int a) { return a + 1; }
#endif
}"));
            request.Targets[0].Defines = new[] { "FEATURE" };

            MutantGenerator.Generate(request).Mutants.ShouldNotBeEmpty();
        }

        /// <summary>
        /// Stryker marks mutants it cannot place in the code as CompileError itself. They are not in the source, so
        /// they must not become Pending, where they would run the original code and look like survivors.
        /// </summary>
        [TestMethod]
        public void ToRecord_StrykerCompileError_IsCompileError()
        {
            Mutant mutant = SampleMutant();
            mutant.ResultStatus = MutantStatus.CompileError;
            mutant.ResultStatusReason = "Could not be injected in code.";

            MutantRecord record = MutantRecords.ToRecord(mutant, new HashSet<int>(), projectRoot);

            record.Status.ShouldBe("CompileError");
            record.StatusReason.ShouldBe("Could not be injected in code.");
        }

        /// <summary>
        /// A rolled back mutant is CompileError even while Stryker still has it as Pending.
        /// </summary>
        [TestMethod]
        public void ToRecord_RolledBack_IsCompileError()
        {
            Mutant mutant = SampleMutant();

            MutantRecord record = MutantRecords.ToRecord(mutant, new HashSet<int> { mutant.Id }, projectRoot);

            record.Status.ShouldBe("CompileError");
            record.StatusReason.ShouldBe("rolled back: does not compile");
        }

        /// <summary>
        /// A mutant Stryker ignored keeps Stryker's reason, and a missing reason becomes an empty string.
        /// </summary>
        [TestMethod]
        public void ToRecord_StrykerIgnored_IsIgnoredWithReason()
        {
            Mutant mutant = SampleMutant();
            mutant.ResultStatus = MutantStatus.Ignored;
            mutant.ResultStatusReason = null!;

            MutantRecord record = MutantRecords.ToRecord(mutant, new HashSet<int>(), projectRoot);

            record.Status.ShouldBe("Ignored");
            record.StatusReason.ShouldBe("");
        }

        /// <summary>
        /// A status the generation never produces (a test result) means a bug, so it is not silently mapped.
        /// </summary>
        [TestMethod]
        public void ToRecord_UnexpectedStatus_Throws()
        {
            Mutant mutant = SampleMutant();
            mutant.ResultStatus = MutantStatus.Killed;

            Should.Throw<InternalGenerationException>(() => MutantRecords.ToRecord(mutant, new HashSet<int>(), projectRoot));
        }

        /// <summary>
        /// A request without sources is rejected before anything is read.
        /// </summary>
        [TestMethod]
        public void Generate_NoSourceFiles_Throws()
        {
            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(Request()));
        }

        /// <summary>
        /// A source file that does not exist is rejected.
        /// </summary>
        [TestMethod]
        public void Generate_MissingSourceFile_Throws()
        {
            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(Request(Path.Combine(targetDirectory, "Missing.cs"))));
        }

        /// <summary>
        /// The same source listed twice is rejected; it would be mutated twice.
        /// </summary>
        [TestMethod]
        public void Generate_DuplicateSourceFile_Throws()
        {
            string source = WriteSource("A.cs", "class A { }");

            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(Request(source, source)));
        }

        /// <summary>
        /// A language version Roslyn cannot read is rejected.
        /// </summary>
        [TestMethod]
        public void Generate_UnreadableLanguageVersion_Throws()
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { }"));
            request.Targets[0].LanguageVersion = "nine";

            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(request));
        }

        /// <summary>
        /// A switch file left by an earlier run is rejected instead of being overwritten.
        /// </summary>
        [TestMethod]
        public void Generate_SwitchFileAlreadyExists_Throws()
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { int M(int a) { return a + 1; } }"));
            File.WriteAllText(Path.Combine(targetDirectory, SwitchSource.FileName), "// left over");

            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(request));
        }

        /// <summary>
        /// The directives in front of a statement whose mutant is switched by an if are resolved, so the generated text
        /// compiles.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesBeforeAStatementSwitchedByAnIf_AreResolved()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int[] items)
    {
        int n =
#if NEVER
            0;
#else
            1;
#endif
        for (int i = 0; i < items.Length; i++)
        {
            n = items[i];
        }

        return n;
    }
}"));
            request.MutatorTypes = new[] { "Update" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldHaveSingleItem().MutatorName.ShouldBe("Update");
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// The directives that cut a declaration whose mutant is switched with the whole block, because the mutated code
        /// assigns or declares a variable, are resolved, so the generated text compiles.
        /// </summary>
        [TestMethod]
        [DataRow("Assignment", "int", "a += 1")]
        [DataRow("Logical", "bool", "d.TryGetValue(1, out int v) && f")]
        public void Generate_DirectivesInsideADeclarationSwitchedWithItsBlock_AreResolved(string type, string valueType, string expression)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    object M(int a, bool f, System.Collections.Generic.Dictionary<int, int> d)
    {
        " + valueType + @" n =
#if NEVER
            default;
#else
            " + expression + @";
#endif
        return n;
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == type && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// The directives that cut a statement or an expression switched with its mutant and end after it are resolved,
        /// wherever in the statement or the expression they start, so the generated text compiles.
        /// </summary>
        [TestMethod]
        [DataRow("Assignment", "n =\n#if NEVER\n        0;\n#else\n        a += 1;\n#endif\n        return n;")]
        [DataRow("Assignment", "n =\n#if NEVER\n        0;\n#else\n        1 + (a += 1);\n#endif\n        return n;")]
        [DataRow("String", "bool r = s is\n#if NEVER\n        \"x\";\n#else\n        \"abc\";\n#endif\n        return r;")]
        [DataRow("String", "bool r = s is\n#if NEVER\n        \"x\";\n#else\n        \"abc\" or \"abd\";\n#endif\n        return r;")]
        public void Generate_DirectivesEndingAfterASwitchedStatementOrExpression_AreResolved(string type, string body)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    object M(int a, int n, string s)
    {
        " + body + @"
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == type && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// The directives of a method whose last statement is switched with its mutant, and which gets a return added at
        /// its end, are resolved, so the generated text compiles.
        /// </summary>
        [TestMethod]
        public void Generate_DirectiveBeforeTheBraceAfterTheAddedReturn_IsResolved()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
        return
#if NEVER
            0;
#else
            a += 1;
#endif
    }
}"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldHaveSingleItem().Status.ShouldBe(MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// A file with mutants is written with the code its define symbols keep: the branch of #if, #elif or #else whose
        /// condition holds, and not the others.
        /// </summary>
        [TestMethod]
        public void Generate_ResolvedDirectives_KeepTheBranchOfTheDefines()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
        int n =
#if ON
            a + 111;
#elif NEVER
            a + 222;
#else
            a + 333;
#endif
        int m =
#if NEVER
            a * 444;
#elif ON
            a * 555;
#else
            a * 666;
#endif
        return n + m;
    }
}"));
            request.Targets[0].Defines = new[] { "ON" };

            GenerationResult result = MutantGenerator.Generate(request);

            ShouldResolveTheDirectives(result);
            string text = result.ModifiedFiles.Single().NewText;
            text.ShouldContain("111");
            text.ShouldContain("555");
            foreach (string leftOut in new[] { "222", "333", "444", "666" })
            {
                text.ShouldNotContain(leftOut);
            }
        }

        /// <summary>
        /// The directives that cut the expression body of a method whose mutant stays at the member level, where the
        /// body becomes a return statement, are resolved.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesInAnExpressionBodyWithAMemberLevelMutant_AreResolved()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a) =>
#if NEVER
        0;
#else
        a += 1;
#endif
}"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == "Assignment" && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// An expression body that starts its line is written with a space after the return that the mutant's copy gets,
        /// with or without directives in front of it, so the text reads back as the mutated code.
        /// </summary>
        [TestMethod]
        [DataRow("    int M(int a) =>\na += 1;\n")]
        [DataRow("    int M(int a) =>\n#if NEVER\n0;\n#else\na += 1;\n#endif\n")]
        public void Generate_ExpressionBodyAtTheStartOfALine_ReadsBack(string member)
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A\n{\n" + member + "}\n"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == "Assignment" && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// A file without mutants is not written, so its directives stay as they are.
        /// </summary>
        [TestMethod]
        public void Generate_FileWithoutMutants_IsNotWritten()
        {
            string mutated = WriteSource("A.cs", "class A\n{\n    int M(int a)\n    {\n        return a + 1;\n    }\n}\n");
            string untouched = WriteSource("B.cs", "#if NEVER\nclass B0\n{\n}\n#else\nclass B\n{\n}\n#endif\n");
            PrepareRequest request = Request(mutated, untouched);

            GenerationResult result = MutantGenerator.Generate(request);

            result.ModifiedFiles.ShouldHaveSingleItem().Path.ShouldBe(mutated);
        }

        /// <summary>
        /// Directives in a section that the define symbols leave out, such as an #error or a #pragma, are left out with
        /// it.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesInALeftOutSection_AreLeftOut()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
#if NEVER
#error never
#pragma warning disable CS0219
#endif
        return a + 1;
    }
}"));

            GenerationResult result = MutantGenerator.Generate(request);

            ShouldResolveTheDirectives(result);
            string text = result.ModifiedFiles.Single().NewText;
            text.ShouldNotContain("#error");
            text.ShouldNotContain("CS0219");
        }

        /// <summary>
        /// A directive that stays, such as #pragma, starts a line wherever the copies of a mutant put it: in front of a
        /// statement switched by an if, in front of an expression switched by a conditional, and in front of the brace
        /// after an added return.
        /// </summary>
        [TestMethod]
        [DataRow("Update", "int n = 1;\n#pragma warning disable CS0219\n        n++;\n        return n;")]
        [DataRow("Arithmetic", "int n =\n#pragma warning disable CS0219\n            a + 1;\n        return n;")]
        [DataRow("Assignment", "return\n#pragma warning disable CS0219\n            a += 1;\n#pragma warning restore CS0219\n")]
        public void Generate_DirectivesThatStay_StartALine(string type, string body)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M(int a)
    {
        " + body + @"
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == type && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
            string text = result.ModifiedFiles.Single().NewText;
            text.ShouldContain("#pragma warning disable CS0219");
            foreach (string line in text.Split('\n').Where(line => line.Contains("#pragma")))
            {
                line.TrimStart().StartsWith("#pragma", StringComparison.Ordinal).ShouldBeTrue(text);
            }
        }

        /// <summary>
        /// The directives in front of a stackalloc array whose initializer is emptied are resolved.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesBeforeAStackallocSwitchedByAConditional_AreResolved()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    int M()
    {
        System.Span<int> n =
#if NEVER
            default;
#else
            stackalloc int[] { 1, 2 };
#endif
        return n.Length;
    }
}"));
            request.MutatorTypes = new[] { "Initializer" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == "Initializer" && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// The directives in front of an expression whose mutant is switched by a conditional are resolved, for each kind
        /// of expression mutant, including those whose replacement reuses a part of the original that starts with the
        /// directives.
        /// </summary>
        [TestMethod]
        [DataRow("Arithmetic", "int", "a + 1")]
        [DataRow("Equality", "bool", "a == 1")]
        [DataRow("Logical", "bool", "f && g")]
        [DataRow("Boolean", "bool", "!f")]
        [DataRow("Bitwise", "int", "a & 1")]
        [DataRow("Bitwise", "int", "a ^ 1")]
        [DataRow("Unary", "int", "-a")]
        [DataRow("Update", "int", "a++")]
        [DataRow("String", "string", "\"x\" + s")]
        [DataRow("NullCoalescing", "string", "s ?? t")]
        [DataRow("Conditional", "int", "f ? 1 : 2")]
        [DataRow("Checked", "int", "checked(a + 1)")]
        [DataRow("Linq", "int", "items.First()")]
        [DataRow("Math", "double", "System.Math.Floor(d)")]
        [DataRow("StringMethod", "string", "s.ToUpper()")]
        [DataRow("Initializer", "int[]", "new int[] { 1, 2 }")]
        [DataRow("Initializer", "object", "new System.Collections.Generic.List<int> { 1, 2 }")]
        public void Generate_DirectivesBeforeAnExpressionSwitchedByAConditional_AreResolved(string type, string valueType, string expression)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
using System.Linq;
class A
{
    object M(int a, bool f, bool g, string s, string t, int[] items, double d)
    {
        " + valueType + @" n =
#if NEVER
            default;
#else
            " + expression + @";
#endif
        return n;
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == type && mutant.Status == MutantRecords.Pending);
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// The directives in front of a block whose mutant is switched by an if are resolved.
        /// </summary>
        [TestMethod]
        public void Generate_DirectivesBeforeABlockSwitchedByAnIf_AreResolved()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
using System.Collections.Generic;
class A
{
    void M(List<int> items)
    {
#if NEVER
        items.Clear();
#else
        items.Add(0);
#endif
        {
            items.Add(1);
        }
    }
}"));
            request.MutatorTypes = new[] { "Block" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldContain(mutant => mutant.MutatorName == "Block" && mutant.OriginalText.StartsWith("{"));
            ShouldResolveTheDirectives(result);
        }

        /// <summary>
        /// A binary mutant whose operator binds looser than the original, switched at the statement level because its
        /// operands declare a variable, is written in parentheses, so its text does not group with the operator around
        /// it and reads back as the recorded mutant.
        /// </summary>
        [TestMethod]
        [DataRow("a || d.TryGetValue(1, out int v) && b", "Logical", "(d.TryGetValue(1, out int v) || b)")]
        [DataRow("(i ^ (d.TryGetValue(1, out int v) ? 1 : 0) & j) == 0", "Bitwise", "((d.TryGetValue(1, out int v) ? 1 : 0) | j)")]
        [DataRow("((d.TryGetValue(1, out int v) ? 1 : 0) & j ^ i) == 0", "Bitwise", "((d.TryGetValue(1, out int v) ? 1 : 0) | j)")]
        public void Generate_LooserBinaryMutantSwitchedAsAStatement_ReadsBackAsRecorded(string condition, string type, string replacement)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
using System.Collections.Generic;
class A
{
    bool M(Dictionary<int, int> d, bool a, bool b, int i, int j)
    {
        if (" + condition + @")
        {
            return true;
        }

        return false;
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.Replacement).ShouldContain(replacement);
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
        }

        /// <summary>
        /// A pattern mutant is written so that its text reads back as the recorded mutant: a removed "not" in front of a
        /// type reads as the older "is" check, and an added "not" or a changed "and"/"or" keeps its operands together,
        /// where the parser would otherwise group them with their neighbours.
        /// </summary>
        [TestMethod]
        [DataRow("o is not string", "Equality", "o is string")]
        [DataRow("c is ' ' or '\\t'", "Equality", "c is not (' ' or '\\t')")]
        [DataRow("v is < 0 or > 10 and < 20", "Logical", "(> 10 or < 20)")]
        [DataRow("v is > 5 or < 0 or 10", "Logical", "(> 5 or < 0) and 10")]
        public void Generate_PatternMutant_ReadsBackAsRecorded(string condition, string type, string replacement)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    bool M(object o, char c, int v)
    {
        return " + condition + @";
    }
}"));
            request.MutatorTypes = new[] { type };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.Replacement).ShouldContain(replacement);
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
        }

        /// <summary>
        /// A collection initializer that the initializer mutant empties is generated: the text the parser reads back for
        /// it is the same code, so the run does not stop as if the generated text had changed meaning.
        /// </summary>
        [TestMethod]
        public void Generate_EmptiedCollectionInitializer_IsGenerated()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
using System.Collections.Generic;
class A
{
    List<int> M()
    {
        return new List<int> { 1, 2 };
    }
}"));
            request.MutatorTypes = new[] { "Initializer" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldHaveSingleItem().MutatorName.ShouldBe("Initializer");
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
        }

        /// <summary>
        /// An unsupported mutator type is rejected as an argument error.
        /// </summary>
        [TestMethod]
        public void Generate_UnsupportedMutatorType_Throws()
        {
            PrepareRequest request = Request(WriteSource("A.cs", "class A { }"));
            request.MutatorTypes = new[] { "Regex" };

            Should.Throw<ArgumentException>(() => MutantGenerator.Generate(request));
        }

        /// <summary>
        /// A property written as an expression that assigns its field on first use reads back once a mutant has turned it
        /// into a getter with a body.
        /// </summary>
        [TestMethod]
        public void Generate_ExpressionBodiedPropertyThatAssigns_ReadsBack()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    private A field;
    private A Lazy => field ??= new A();
    A M() { return Lazy; }
}"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldNotBeEmpty();
            result.Mutants.ShouldAllBe(mutant => mutant.Status == "Pending");
        }

        /// <summary>
        /// A local function written as an expression reads back and compiles once a mutant has given it a body in braces.
        /// The members that are written the same way always did.
        /// </summary>
        [TestMethod]
        [DataRow("bool M(bool next) { bool seen = false; void Note(bool value) => seen |= value; Note(next); return seen; }")]
        [DataRow("int M(int next) { int sum = 0; int Add(int value) => sum += value; return Add(next); }")]
        [DataRow("int M(int next) { static int Add(int value) => value += 1; return Add(next); }")]
        [DataRow("int M(int next) { int sum = 0; void Add(int value) { void Now() => sum += value; Now(); } Add(next); return sum; }")]
        [DataRow("int M(int next) { int sum = 0; void Add(int value) => sum += value; // a comment\n Add(next); return sum; }")]
        [DataRow("async Task<int> M(Task<int> next) { int sum = 0; async Task Add() => sum += await next; await Add(); return sum; }")]
        [DataRow("async Task<int> M(Task<int> next) { int sum = 0; async Task<int> Add() => sum += await next; return await Add(); }")]
        public void Generate_LocalFunctionAsAnExpressionThatAssigns_IsMutated(string member)
        {
            PrepareRequest request = Request(WriteSource("A.cs", "using System.Threading.Tasks;\nclass A\n{\n    " + member + "\n}\n"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            ShouldHaveOnlyMutantsThatCompile(result);
        }

        /// <summary>
        /// A local function written as an expression that declares a variable reads back too: its mutants are switched
        /// around the whole expression, which gives the function a body in braces.
        /// </summary>
        [TestMethod]
        public void Generate_LocalFunctionAsAnExpressionThatDeclaresAVariable_IsMutated()
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
class A
{
    bool M(string text)
    {
        bool IsMany(string value) => int.TryParse(value, out int number) && number > 1;
        return IsMany(text);
    }
}"));
            request.MutatorTypes = new[] { "Logical" };

            GenerationResult result = MutantGenerator.Generate(request);

            ShouldHaveOnlyMutantsThatCompile(result);
        }

        /// <summary>
        /// A lambda that returns nothing gets a body in braces without a return, so its mutants compile. One that returns a
        /// value keeps returning it.
        /// </summary>
        [TestMethod]
        [DataRow("bool M(bool next) { bool seen = false; Action<bool> note = value => seen |= value; note(next); return seen; }")]
        [DataRow("int M(int next) { int sum = 0; Action add = () => sum += next; add(); return sum; }")]
        [DataRow("int M(int next) { int sum = 0; Func<int, int> add = value => sum += value; return add(next); }")]
        [DataRow("async Task<int> M(Task<int> next) { int sum = 0; Func<Task> add = async () => sum += await next; await add(); return sum; }")]
        [DataRow("async Task<int> M(Task<int> next) { int sum = 0; Func<Task<int>> add = async () => sum += await next; return await add(); }")]
        [DataRow("int M(int next) { int sum = 0; Action Add(int value) => () => sum += value; Add(next)(); return sum; }")]
        public void Generate_LambdaThatAssigns_IsMutated(string member)
        {
            PrepareRequest request = Request(WriteSource("A.cs", "using System;\nusing System.Threading.Tasks;\nclass A\n{\n    " + member + "\n}\n"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            ShouldHaveOnlyMutantsThatCompile(result);
        }

        /// <summary>
        /// When the only mutant of a local function or a lambda does not compile, it is taken out again and the mutants of the
        /// rest of the file stay.
        /// </summary>
        [TestMethod]
        [DataRow("void Note(string value) => text += value;")]
        [DataRow("Action<string> Note = value => text += value;")]
        public void Generate_OnlyMutantOfAFunctionDoesNotCompile_KeepsTheOthers(string function)
        {
            PrepareRequest request = Request(WriteSource("A.cs", @"
using System;
class A
{
    string M(string next, int count)
    {
        string text = """";
        " + function + @"
        Note(next);
        count += 1;
        return text + count;
    }
}"));
            request.MutatorTypes = new[] { "Assignment" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.Select(mutant => mutant.Replacement + ": " + mutant.Status)
                .ShouldBe(new[] { "text -= value: CompileError", "count -= 1: Pending" }, ignoreOrder: true);
            GeneratedErrors(result).ShouldBeEmpty();
        }

        /// <summary>
        /// The mutated files compile in a target whose response file turns warnings into errors: mutated code can return null
        /// where the original does not, or leave code unreachable. A source that turns warnings on again changes nothing.
        /// </summary>
        [TestMethod]
        [DataRow("\n")]
        [DataRow("\r\n")]
        public void Generate_TargetTreatsWarningsAsErrors_MutatedFilesHaveNoWarnings(string newLine)
        {
            string source = @"#nullable enable
class A
{
    private readonly string name;
#pragma warning disable CS0219
    A(string name) { this.name = name; }
#pragma warning restore
    string Name() { return name; }
    int Kind(string text) => text switch { ""a"" => 1 + 2, _ => 3 };
}".Replace("\r\n", "\n").Replace("\n", newLine);
            PrepareRequest request = Request(WriteSource("A.cs", source));
            request.MutatorTypes = new[] { "Block", "Statement", "Arithmetic", "Equality" };

            GenerationResult result = MutantGenerator.Generate(request);

            result.Mutants.ShouldNotBeEmpty();
            WarningsAsErrors(source).ShouldBeEmpty();
            WarningsAsErrors(result.ModifiedFiles.Single().NewText, result.Switches.Single().Text).ShouldBeEmpty();
        }

        private static void ShouldHaveOnlyMutantsThatCompile(GenerationResult result)
        {
            result.Mutants.ShouldNotBeEmpty();
            result.Mutants.ShouldAllBe(mutant => mutant.Status == "Pending");
            GeneratedErrors(result).ShouldBeEmpty();
        }

        private static IReadOnlyList<Diagnostic> GeneratedErrors(GenerationResult result)
        {
            return TestCompilation.Errors(result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray());
        }

        private static IReadOnlyList<string> WarningsAsErrors(params string[] sources)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            CSharpCompilation compilation = CSharpCompilation.Create(
                "Target",
                sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions)),
                TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    generalDiagnosticOption: ReportDiagnostic.Error,
                    warningLevel: 4,
                    nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && !diagnostic.IsSuppressed)
                .Select(diagnostic => diagnostic.ToString())
                .ToList();
        }

        private string WriteSource(string name, string text, bool withByteOrderMark = false)
        {
            string path = Path.Combine(targetDirectory, name);
            File.WriteAllText(path, text, new UTF8Encoding(withByteOrderMark));
            return path;
        }

        private PrepareRequest Request(params string[] sourceFiles)
        {
            return new PrepareRequest
            {
                ProjectRoot = projectRoot,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = targetDirectory,
                        SourceFiles = sourceFiles,
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                    },
                },
                MutatorTypes = new[] { "Arithmetic", "Equality", "Logical", "Boolean" },
                DryRun = true,
                SessionDirectory = Path.Combine(projectRoot, "Library", "UniMutation", "session"),
            };
        }

        // The generated text compiles with the switch and holds none of the source's conditional or region directives.
        private static void ShouldResolveTheDirectives(GenerationResult result)
        {
            string[] generated = result.ModifiedFiles.Select(file => file.NewText).Append(result.Switches.Single().Text).ToArray();
            TestCompilation.Errors(generated).ShouldBeEmpty();
            string text = result.ModifiedFiles.Single().NewText;
            foreach (string directive in new[] { "#if", "#elif", "#else", "#endif", "#region", "#endregion" })
            {
                CountOf(text, directive).ShouldBe(0, text);
            }
        }

        // Cuts the record's span out of the file with its 1-based, end-exclusive line and column.
        private static string Slice(MutantRecord mutant)
        {
            string[] lines = File.ReadAllText(mutant.FilePath).TrimStart('﻿').Split('\n');
            if (mutant.StartLine == mutant.EndLine)
            {
                return lines[mutant.StartLine - 1].Substring(mutant.StartColumn - 1, mutant.EndColumn - mutant.StartColumn);
            }

            StringBuilder builder = new StringBuilder(lines[mutant.StartLine - 1].Substring(mutant.StartColumn - 1));
            for (int line = mutant.StartLine; line < mutant.EndLine - 1; line++)
            {
                builder.Append('\n').Append(lines[line]);
            }

            builder.Append('\n').Append(lines[mutant.EndLine - 1].Substring(0, mutant.EndColumn - 1));
            return builder.ToString();
        }

        private Mutant SampleMutant()
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText("class A { int M(int a) { return a + 1; } }", path: Path.Combine(targetDirectory, "A.cs"));
            SyntaxNode original = tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>().Single();
            return new Mutant
            {
                Id = 4,
                Mutation = new Mutation
                {
                    OriginalNode = original,
                    ReplacementNode = SyntaxFactory.ParseExpression("a - 1"),
                    DisplayName = "Arithmetic mutation",
                    Type = Mutator.Arithmetic,
                },
                ResultStatus = MutantStatus.Pending,
            };
        }

        private static int CountOf(string text, string value)
        {
            int count = 0;
            for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0;
                 index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }

        private static string Sha256Hex(byte[] bytes)
        {
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        }
    }
}
