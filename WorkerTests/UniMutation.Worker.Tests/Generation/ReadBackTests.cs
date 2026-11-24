using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class ReadBackTests
    {
        /// <summary>
        /// "(a || b) &amp;&amp; c" built without parentheses is written as text that the parser groups as
        /// "a || (b &amp;&amp; c)", another expression, so it does not read back.
        /// </summary>
        [TestMethod]
        public void ReadsBackAs_RegroupedOperands_IsFalse()
        {
            ExpressionSyntax written = SyntaxFactory.BinaryExpression(
                SyntaxKind.LogicalAndExpression, SyntaxFactory.ParseExpression("a || b"), SyntaxFactory.IdentifierName("c"));

            ReadBack.ReadsBackAs(written, SyntaxFactory.ParseExpression(written.ToFullString())).ShouldBeFalse(written.ToFullString());
        }

        /// <summary>
        /// "a - -b" built without a space between the operators is written as "a--b", which the parser reads as a
        /// decrement, so it does not read back.
        /// </summary>
        [TestMethod]
        public void ReadsBackAs_MergedTokens_IsFalse()
        {
            ExpressionSyntax written = SyntaxFactory.BinaryExpression(
                SyntaxKind.SubtractExpression,
                SyntaxFactory.IdentifierName("a"),
                SyntaxFactory.PrefixUnaryExpression(SyntaxKind.UnaryMinusExpression, SyntaxFactory.IdentifierName("b")));

            ReadBack.ReadsBackAs(written, SyntaxFactory.ParseExpression(written.ToFullString())).ShouldBeFalse(written.ToFullString());
        }

        /// <summary>
        /// A tree whose text parses into the same nodes and tokens reads back, even when the parser stores a list of
        /// one statement differently from the rewritten tree.
        /// </summary>
        [TestMethod]
        public void ReadsBackAs_SameCodeWithListStoredDifferently_IsTrue()
        {
            SyntaxNode parsed = CSharpSyntaxTree.ParseText(@"
class A
{
    void N(bool given, string name)
    {
        if (given)
        {
            throw new System.ArgumentException(name + "" is given more than once."");
        }
    }
}").GetRoot();
            BlockSyntax body = parsed.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().Body!;
            SyntaxNode rewritten = parsed.ReplaceNode(body, body.WithStatements(SyntaxFactory.List(body.Statements.ToArray())));

            rewritten.IsEquivalentTo(parsed, false).ShouldBeFalse("the parser no longer stores this body as a list of one");
            ReadBack.ReadsBackAs(rewritten, CSharpSyntaxTree.ParseText(rewritten.ToFullString()).GetRoot()).ShouldBeTrue();
        }
    }
}
