using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The code that is not to be mutated, given as a regular expression that is looked for in one statement at a time.
    /// </summary>
    internal sealed class ExcludedCode
    {
        /// <summary>The status reason of a mutant that does not run because its code is left out.</summary>
        public const string Reason = "left out by --exclude-code";

        private static readonly IReadOnlySet<string> NoSpaceAfter = new HashSet<string> { "(", "[", "." };
        private static readonly IReadOnlySet<string> NoSpaceBefore = new HashSet<string> { ")", "]", ".", ",", ";" };

        private readonly Regex expression;

        /// <exception cref="System.ArgumentException">The expression is not a regular expression.</exception>
        public ExcludedCode(string expression)
        {
            this.expression = new Regex(expression, RegexOptions.CultureInvariant);
        }

        /// <summary>
        /// Whether <paramref name="mutated"/>, the code that a mutant changes, is left out: the statement that it is in matches, and
        /// so does every statement inside it.
        /// </summary>
        public bool Holds(SyntaxNode mutated)
        {
            IEnumerable<SyntaxNode> inside = mutated.DescendantNodesAndSelf().Where(IsStatement);
            // Emptying a block changes nothing of the statement that the block belongs to.
            SyntaxNode? around = mutated is BlockSyntax ? null : mutated.AncestorsAndSelf().FirstOrDefault(IsUnit);
            List<SyntaxNode> units = (around == null ? inside : inside.Append(around)).Distinct().ToList();
            return units.Count > 0 && units.All(Matches);
        }

        /// <summary>
        /// Whether the expression matches any code under <paramref name="root"/>, mutated or not.
        /// </summary>
        public bool MatchesAnyIn(SyntaxNode root)
        {
            return root.DescendantNodes().Where(IsUnit).Any(Matches);
        }

        // What the expression is looked for in: a statement or, for code that is in none, the expression that stands for a body
        // or the whole declaration.
        private static bool IsUnit(SyntaxNode node)
        {
            return IsStatement(node) || node is ArrowExpressionClauseSyntax || node is MemberDeclarationSyntax;
        }

        private static bool IsStatement(SyntaxNode node)
        {
            return node is StatementSyntax && node is not BlockSyntax;
        }

        private bool Matches(SyntaxNode unit)
        {
            // The text of a type or a namespace is that of everything in it.
            return unit is not (BaseTypeDeclarationSyntax or BaseNamespaceDeclarationSyntax) && expression.IsMatch(OwnText(unit));
        }

        // The code without that of the statements inside it. Comments and line breaks become one space, or none where code has none
        // when it is written on one line, so the expression does not have to care about them.
        private static string OwnText(SyntaxNode unit)
        {
            SyntaxNode code = unit is ArrowExpressionClauseSyntax arrow ? arrow.Expression : unit;
            StringBuilder builder = new StringBuilder();
            SyntaxToken last = default;
            foreach (SyntaxToken token in code.DescendantTokens(node => node == code || node is not StatementSyntax))
            {
                bool isApart = last.HasTrailingTrivia || token.HasLeadingTrivia;
                if (builder.Length > 0 && isApart && !NoSpaceAfter.Contains(last.Text) && !NoSpaceBefore.Contains(token.Text))
                {
                    builder.Append(' ');
                }

                builder.Append(token.Text);
                last = token;
            }

            return builder.ToString();
        }
    }
}
