using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Changes;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Changes
{
    [TestClass]
    public sealed class ChangedMembersTests
    {
        private const string FilePath = "/project/Assets/Target/A.cs";

        /// <summary>
        /// Only the member whose code changed counts, whatever kind of member it is. Each source has one member that changed and
        /// one that did not.
        /// </summary>
        [TestMethod]
        [DataRow("int M() { return 1; }", "int M() { return 2; }")]
        [DataRow("int M() => 1;", "int M() => 2;")]
        [DataRow("int M() { return 1; }", "int M() { int Local() { return 1; } return Local(); }")]
        [DataRow("int M() { return 1; }", "long M() { return 1; }")]
        [DataRow("int M(int a) { return 1; }", "int M(int b) { return 1; }")]
        [DataRow("int M() { return 1; }", "[System.Obsolete] int M() { return 1; }")]
        [DataRow("int P { get { return 1; } }", "int P { get { return 2; } }")]
        [DataRow("int P => 1;", "int P => 2;")]
        [DataRow("int this[int i] => i;", "int this[int i] => i + 1;")]
        [DataRow("A() { x = 1; }", "A() { x = 2; }")]
        [DataRow("~A() { x = 1; }", "~A() { x = 2; }")]
        [DataRow("public static A operator +(A a, A b) => a;", "public static A operator +(A a, A b) => b;")]
        [DataRow("int f = 1;", "int f = 2;")]
        [DataRow("string M() { return \"a b\"; }", "string M() { return \"a  b\"; }")]
        [DataRow("string M() { return $\"a b{x}\"; }", "string M() { return $\"a  b{x}\"; }")]
        [DataRow("char M() { return 'a'; }", "char M() { return 'b'; }")]
        public void Contains_OneMemberChanged_IsTrueForThatOne(string before, string after)
        {
            const string Other = "int x; int Other() { return x + 1; }";
            SyntaxNode now = Parse("class A { " + after + " " + Other + " }");

            ChangedMembers changed = Changed("class A { " + before + " " + Other + " }", now);

            foreach (MemberDeclarationSyntax member in Members(now))
            {
                bool isOther = Other.Contains(member.ToString());
                changed.Contains(member.DescendantNodes().Last()).ShouldBe(!isOther, member.ToString());
            }
        }

        /// <summary>
        /// What does not change the code of a member does not count: comments, indentation, line ends, its place in the file, other
        /// members before it, and what is not compiled.
        /// </summary>
        [TestMethod]
        [DataRow("class A { /* new */ int M() { /* new */ return 1; /* new */ } }")]
        [DataRow("// new\nclass A { /// <summary>new</summary>\n int M() { return 1; } }")]
        [DataRow("class A\r\n{\r\n    int M()\r\n    {\r\n        return 1;\r\n    }\r\n}\r\n")]
        [DataRow("using System;\nclass A : IDisposable { public void Dispose() { } int M() { return 1; } }")]
        [DataRow("class A { int M() {\n#if NOT_DEFINED\nreturn 2;\n#endif\nreturn 1; } }")]
        [DataRow("class B { } class A { int M() { return 1; } int N() { return 2; } }")]
        public void Contains_SameCode_IsFalse(string after)
        {
            SyntaxNode now = Parse(after);

            ChangedMembers changed = Changed("\uFEFFclass A { int M() { return 1; } }", now);

            changed.Contains(BodyOfM(now)).ShouldBeFalse();
        }

        /// <summary>
        /// The same code in another type is another member: of a class that was renamed, or in a type inside it.
        /// </summary>
        [TestMethod]
        [DataRow("class B { int M() { return 1; } }")]
        [DataRow("class A<T> { int M() { return 1; } }")]
        [DataRow("class A { class C { int M() { return 1; } } }")]
        [DataRow("namespace N { class A { int M() { return 1; } } }")]
        public void Contains_SameCodeInAnotherType_IsTrue(string after)
        {
            SyntaxNode now = Parse(after);

            ChangedMembers changed = Changed("class A { int M() { return 1; } }", now);

            changed.Contains(BodyOfM(now)).ShouldBeTrue();
        }

        /// <summary>
        /// Everything in a new file has changed.
        /// </summary>
        [TestMethod]
        public void Contains_NewFile_IsTrue()
        {
            SyntaxNode now = Parse("class A { int M() { return 1; } }");

            Changed(null, now).Contains(BodyOfM(now)).ShouldBeTrue();
        }

        /// <summary>
        /// Code in no member, such as what a record gives to its base, counts as changed: too much runs rather than too little.
        /// </summary>
        [TestMethod]
        public void Contains_CodeOutsideTheMembers_IsTrue()
        {
            const string Source = "record B(int X); record A(int X) : B(X + 1);";
            SyntaxNode now = Parse(Source);

            Changed(Source, now).Contains(now.DescendantNodes().OfType<BinaryExpressionSyntax>().Single()).ShouldBeTrue();
        }

        private static ChangedMembers Changed(string? before, SyntaxNode now)
        {
            return new ChangedMembers(new[] { new ChangedSource(now.SyntaxTree.FilePath, before, Array.Empty<LineRangeRecord>()) }, (CSharpParseOptions)now.SyntaxTree.Options);
        }

        private static SyntaxNode BodyOfM(SyntaxNode root)
        {
            return root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(method => method.Identifier.Text == "M").Body!;
        }

        private static MemberDeclarationSyntax[] Members(SyntaxNode root)
        {
            return root.DescendantNodes().OfType<TypeDeclarationSyntax>().Single().Members.ToArray();
        }

        private static SyntaxNode Parse(string text)
        {
            return CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp9), FilePath).GetRoot();
        }
    }
}
