using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Mutants;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Puts a space between touching tokens that would read back as different tokens once written as text. Stryker
    /// builds mutated expressions as trees and only copies the whitespace the original operator had, so "a+-b" mutated
    /// to subtraction prints as "a--b", which the parser reads as a decrement.
    /// </summary>
    internal static class TokenSeparator
    {
        /// <summary>
        /// Separates the tokens inside the mutations placed in <paramref name="tree"/>; the rest of the file is the
        /// original text and stays as it is. Returns <paramref name="tree"/> itself when nothing touches.
        /// </summary>
        public static SyntaxTree SeparateMutations(SyntaxTree tree)
        {
            SyntaxNode root = tree.GetRoot();
            IEnumerable<SyntaxToken> candidates = MutantPlacer.GetAllMutations(root)
                .SelectMany(entry => entry.node.DescendantTokens());
            HashSet<SyntaxToken> touching = Touching(candidates);
            if (touching.Count == 0)
            {
                return tree;
            }

            return tree.WithRootAndOptions(Separate(root, touching), tree.Options);
        }

        /// <summary>
        /// Separates every pair of touching tokens in <paramref name="node"/>, such as a mutation's replacement before
        /// it is shown in a report.
        /// </summary>
        public static SyntaxNode SeparateAll(SyntaxNode node)
        {
            HashSet<SyntaxToken> touching = Touching(node.DescendantTokens());
            return touching.Count == 0 ? node : Separate(node, touching);
        }

        private static HashSet<SyntaxToken> Touching(IEnumerable<SyntaxToken> candidates)
        {
            HashSet<SyntaxToken> touching = new HashSet<SyntaxToken>();
            foreach (SyntaxToken token in candidates)
            {
                SyntaxToken next = token.GetNextToken();
                if (next.IsKind(SyntaxKind.None) || next.IsKind(SyntaxKind.EndOfFileToken))
                {
                    continue;
                }

                if (KeepsApart(token.TrailingTrivia) || KeepsApart(next.LeadingTrivia) || InsideStringText(token) || InsideStringText(next))
                {
                    continue;
                }

                // The lexer is the judge: if the joined text no longer starts with the left token, they merged.
                SyntaxToken first = SyntaxFactory.ParseTokens(token.Text + next.Text).First();
                if (first.Text != token.Text)
                {
                    touching.Add(token);
                }
            }

            return touching;
        }

        // Only trivia that reaches the written text keeps two tokens apart. The elastic marker of a token the syntax
        // factory built is empty, and the directives the written text resolves go with the code they leave out.
        private static bool KeepsApart(SyntaxTriviaList trivia)
        {
            return trivia.Any(item => item.FullSpan.Length > 0 && DirectiveResolver.IsWritten(item));
        }

        // The parts of an interpolated string touch by design and are not separate tokens to the lexer.
        private static bool InsideStringText(SyntaxToken token)
        {
            return token.Parent is InterpolatedStringExpressionSyntax ||
                token.Parent is InterpolatedStringTextSyntax ||
                token.Parent is InterpolationFormatClauseSyntax;
        }

        private static SyntaxNode Separate(SyntaxNode root, HashSet<SyntaxToken> touching)
        {
            return root.ReplaceTokens(touching, (original, rewritten) => rewritten.WithTrailingTrivia(SyntaxFactory.Space));
        }
    }
}
