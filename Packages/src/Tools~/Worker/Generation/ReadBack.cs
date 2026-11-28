using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Checks that generated source text means the tree it was written from. Unity compiles the text, so a tree whose
    /// text the parser reads differently (operands that regroup, tokens that merge) would run other code than the
    /// recorded mutants.
    /// </summary>
    internal static class ReadBack
    {
        /// <summary>
        /// True when <paramref name="readBack"/>, parsed from the text of <paramref name="written"/>, is the same code:
        /// the same nodes and tokens in document order, each of the same kind, under the parent at the same position,
        /// with the same text and the same missing tokens.
        /// </summary>
        // IsEquivalentTo is not used, because it also compares how lists are stored: the parser keeps the body of a
        // method made of one long statement as a list, while a body rewritten during generation keeps the statement
        // itself, which is the same code.
        public static bool ReadsBackAs(SyntaxNode written, SyntaxNode readBack)
        {
            List<SyntaxNodeOrToken> expected = written.DescendantNodesAndTokensAndSelf().ToList();
            List<SyntaxNodeOrToken> actual = readBack.DescendantNodesAndTokensAndSelf().ToList();
            if (expected.Count != actual.Count)
            {
                return false;
            }

            Dictionary<SyntaxNode, int> expectedPositions = new Dictionary<SyntaxNode, int>();
            Dictionary<SyntaxNode, int> actualPositions = new Dictionary<SyntaxNode, int>();
            for (int index = 0; index < expected.Count; index++)
            {
                SyntaxNodeOrToken left = expected[index];
                SyntaxNodeOrToken right = actual[index];
                if (Kind(left) != Kind(right) || left.IsMissing != right.IsMissing)
                {
                    return false;
                }

                if (left.IsToken && left.AsToken().Text != right.AsToken().Text)
                {
                    return false;
                }

                if (ParentPosition(left, expectedPositions) != ParentPosition(right, actualPositions))
                {
                    return false;
                }

                if (left.IsNode)
                {
                    expectedPositions[left.AsNode()!] = index;
                    actualPositions[right.AsNode()!] = index;
                }
            }

            return true;
        }

        // The parser reads an empty "{}" after "new T" as an object initializer, so the emptied collection initializer of
        // an initializer mutant counts as one: with nothing in it, both create the object and add or set nothing.
        private static SyntaxKind Kind(SyntaxNodeOrToken item)
        {
            return item.AsNode() is InitializerExpressionSyntax initializer &&
                   initializer.IsKind(SyntaxKind.CollectionInitializerExpression) && initializer.Expressions.Count == 0
                ? SyntaxKind.ObjectInitializerExpression
                : item.Kind();
        }

        // A parent comes before its children in document order, so its position is already known.
        private static int ParentPosition(SyntaxNodeOrToken item, Dictionary<SyntaxNode, int> positions)
        {
            return item.Parent == null ? -1 : positions[item.Parent];
        }
    }
}
