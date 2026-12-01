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

        /// <summary>
        /// An emptied collection initializer, as the initializer mutant writes it, reads back: the parser takes "{}" for an
        /// empty object initializer, which is the same code, since neither adds or sets anything.
        /// </summary>
        [TestMethod]
        public void ReadsBackAs_EmptiedCollectionInitializer_IsTrue()
        {
            ObjectCreationExpressionSyntax parsed = (ObjectCreationExpressionSyntax)SyntaxFactory.ParseExpression("new List<int> { 1, 2 }");
            ExpressionSyntax written = parsed.WithInitializer(SyntaxFactory.InitializerExpression(SyntaxKind.CollectionInitializerExpression));

            ReadBack.ReadsBackAs(written, SyntaxFactory.ParseExpression(written.ToFullString())).ShouldBeTrue(written.ToFullString());
        }

        /// <summary>
        /// A collection initializer that still holds elements is not taken for an object initializer.
        /// </summary>
        [TestMethod]
        public void ReadsBackAs_CollectionInitializerWithElementsAgainstObjectInitializer_IsFalse()
        {
            ExpressionSyntax written = SyntaxFactory.ParseExpression("new C { A }");
            ExpressionSyntax readBack = ((ObjectCreationExpressionSyntax)written).WithInitializer(
                SyntaxFactory.InitializerExpression(
                    SyntaxKind.ObjectInitializerExpression,
                    SyntaxFactory.SingletonSeparatedList<ExpressionSyntax>(SyntaxFactory.IdentifierName("A"))));

            ReadBack.ReadsBackAs(written, readBack).ShouldBeFalse();
        }
    }
}
