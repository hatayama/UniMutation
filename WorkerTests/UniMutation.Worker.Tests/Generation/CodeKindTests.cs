using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Abstractions;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class CodeKindTests
    {
        /// <summary>
        /// A mutant in the condition of an assert statement makes the assert fail for every caller, whatever the test checks.
        /// </summary>
        [TestMethod]
        [DataRow("Debug.Assert(a > 0 && b > 0, \"m\");")]
        [DataRow("System.Diagnostics.Debug.Assert(a > 0 && b > 0);")]
        [DataRow("Trace.Assert(a > 0 && b > 0);")]
        [DataRow("Assert.IsTrue(a > 0 && b > 0);")]
        [DataRow("UnityEngine.Assertions.Assert.IsTrue(a > 0 && b > 0);")]
        public void Of_InAnAssertStatement_IsPrecondition(string statement)
        {
            SyntaxNode node = Node<BinaryExpressionSyntax>("void M(int a, int b) { " + statement + " }", "a > 0");

            CodeKind.Of(node, Mutator.Equality).ShouldBe(MutantKind.Precondition);
        }

        /// <summary>
        /// A mutant in the condition of an if that only throws makes it throw for every caller.
        /// </summary>
        [TestMethod]
        [DataRow("if (a > 0 && b > 0) throw new System.ArgumentException(\"m\");")]
        [DataRow("if (a > 0 && b > 0) { throw new System.ArgumentException(\"m\"); }")]
        public void Of_InTheConditionOfAnIfThatOnlyThrows_IsPrecondition(string statement)
        {
            SyntaxNode node = Node<BinaryExpressionSyntax>("void M(int a, int b) { " + statement + " }", "a > 0");

            CodeKind.Of(node, Mutator.Equality).ShouldBe(MutantKind.Precondition);
        }

        /// <summary>
        /// An if that does more than throw, or has an else, decides what the code does, so its condition is no precondition.
        /// A call that is not a statement of its own is used for its value, and a method named like an assert is not one.
        /// </summary>
        [TestMethod]
        [DataRow("if (a > 0 && b > 0) { b = 1; throw new System.ArgumentException(\"m\"); }")]
        [DataRow("if (a > 0 && b > 0) throw new System.ArgumentException(\"m\"); else b = 1;")]
        [DataRow("if (a > 0 && b > 0) return;")]
        [DataRow("bool ok = Check(a > 0 && b > 0);")]
        [DataRow("Asserts.IsTrue(a > 0 && b > 0);")]
        public void Of_InOtherCode_IsOther(string statement)
        {
            SyntaxNode node = Node<BinaryExpressionSyntax>("void M(int a, int b) { " + statement + " }", "a > 0");

            CodeKind.Of(node, Mutator.Equality).ShouldBe(MutantKind.Other);
        }

        /// <summary>
        /// Removing the throw of a guard is what a test of the guard detects, so emptying its block is not a precondition.
        /// </summary>
        [TestMethod]
        public void Of_TheBlockOfAnIfThatOnlyThrows_IsOther()
        {
            SyntaxNode node = Node<BlockSyntax>("void M(int a) { if (a > 0) { throw new System.ArgumentException(); } }", "{ throw");

            CodeKind.Of(node, Mutator.Block).ShouldBe(MutantKind.Other);
        }

        /// <summary>
        /// Emptying the whole body of a method, constructor, accessor or local function breaks every caller of it.
        /// </summary>
        [TestMethod]
        [DataRow("void M(int a) { a = 1; }", "{ a = 1; }")]
        [DataRow("A(int a) { a = 1; }", "{ a = 1; }")]
        [DataRow("int P { get { return 1; } }", "{ return 1; }")]
        [DataRow("void M() { void L(int a) { a = 1; } L(1); }", "{ a = 1; }")]
        public void Of_TheBodyOfAMember_IsWholeBody(string member, string body)
        {
            SyntaxNode node = Node<BlockSyntax>(member, body);

            CodeKind.Of(node, Mutator.Block).ShouldBe(MutantKind.WholeBody);
        }

        /// <summary>
        /// A block inside a method, or the body of a lambda, is a part of what the method does.
        /// </summary>
        [TestMethod]
        [DataRow("void M(int a) { if (a > 0) { a = 1; } }", "{ a = 1; }")]
        [DataRow("void M() { System.Action<int> f = a => { a = 1; }; }", "{ a = 1; }")]
        public void Of_ABlockInsideAMethod_IsOther(string member, string block)
        {
            SyntaxNode node = Node<BlockSyntax>(member, block);

            CodeKind.Of(node, Mutator.Block).ShouldBe(MutantKind.Other);
        }

        /// <summary>
        /// An expression-bodied member has no block to empty, so its mutants change a part of what it does.
        /// </summary>
        [TestMethod]
        public void Of_TheExpressionOfAnExpressionBodiedMember_IsOther()
        {
            SyntaxNode node = Node<BinaryExpressionSyntax>("int M(int a) => a + 1;", "a + 1");

            CodeKind.Of(node, Mutator.Arithmetic).ShouldBe(MutantKind.Other);
        }

        // The node of the given type whose text starts with the given text, in a class A holding the member.
        private static SyntaxNode Node<T>(string member, string text) where T : SyntaxNode
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText("class A { " + member + " }").GetRoot();
            return root.DescendantNodes().OfType<T>().Where(node => node.ToString().StartsWith(text)).OrderBy(node => node.Span.Length).First();
        }
    }
}
