using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Writes the text of a mutated file with its conditional compilation resolved: only the code that the file's define
    /// symbols keep, without #if, #elif, #else, #endif, #region and #endregion. The compiler's warnings are off in it.
    /// </summary>
    // The mutated tree holds the directives as trivia that the generation moves and copies with the code around a
    // mutant, and a copy of a statement or an expression can hold an #if whose #endif is outside it. The tree is still
    // right, but its text no longer pairs the directives. Writing the code the compiler reads with the same symbols keeps
    // the text equal to the tree, wherever the directives were.
    internal static class DirectiveResolver
    {
        private static readonly HashSet<SyntaxKind> ResolvedKinds = new HashSet<SyntaxKind>
        {
            SyntaxKind.IfDirectiveTrivia,
            SyntaxKind.ElifDirectiveTrivia,
            SyntaxKind.ElseDirectiveTrivia,
            SyntaxKind.EndIfDirectiveTrivia,
            SyntaxKind.RegionDirectiveTrivia,
            SyntaxKind.EndRegionDirectiveTrivia,
        };

        // Mutated code earns warnings that the original does not, such as a null that is returned or code that is never
        // reached, and a project can have the compiler treat warnings as errors.
        private const string WarningsOff = "#pragma warning disable";

        /// <summary>
        /// The text of <paramref name="root"/> as <see cref="Write"/> has it, below a line that turns the warnings off.
        /// </summary>
        public static string WriteWithoutWarnings(SyntaxNode root)
        {
            return WarningsOff + NewLine(root) + Write(root);
        }

        /// <summary>
        /// The text of <paramref name="root"/> without the resolved directives, the code they leave out and the directives
        /// that turn warnings on again. Each other directive, such as #nullable, starts a line.
        /// </summary>
        public static string Write(SyntaxNode root)
        {
            string newLine = NewLine(root);
            StringBuilder text = new StringBuilder();
            foreach (SyntaxToken token in root.DescendantTokens())
            {
                WriteTrivia(text, token.LeadingTrivia, newLine);
                text.Append(token.Text);
                WriteTrivia(text, token.TrailingTrivia, newLine);
            }

            return text.ToString();
        }

        /// <summary>
        /// Whether <see cref="Write"/> writes <paramref name="trivia"/>: false for the resolved directives, a directive in a
        /// section the symbols leave out, the code they leave out, and a directive that turns warnings on again.
        /// </summary>
        public static bool IsWritten(SyntaxTrivia trivia)
        {
            return !IsLeftOut(trivia);
        }

        private static string NewLine(SyntaxNode root)
        {
            return root.ToFullString().Contains("\r\n") ? "\r\n" : "\n";
        }

        private static void WriteTrivia(StringBuilder text, SyntaxTriviaList trivia, string newLine)
        {
            foreach (SyntaxTrivia item in trivia)
            {
                if (IsLeftOut(item))
                {
                    continue;
                }

                if (item.IsDirective)
                {
                    StartLine(text, newLine);
                }

                text.Append(item.ToFullString());
            }
        }

        // A directive in a section the symbols leave out goes with it: an #error there must not become active code.
        private static bool IsLeftOut(SyntaxTrivia trivia)
        {
            if (trivia.IsKind(SyntaxKind.DisabledTextTrivia))
            {
                return true;
            }

            if (!trivia.IsDirective)
            {
                return false;
            }

            return ResolvedKinds.Contains(trivia.Kind()) ||
                !((DirectiveTriviaSyntax)trivia.GetStructure()!).IsActive ||
                RestoresWarnings(trivia);
        }

        private static bool RestoresWarnings(SyntaxTrivia trivia)
        {
            return trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax pragma &&
                !pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword);
        }

        // The copies of a mutant can put code in front of a directive on its line, where the parser does not read it as
        // a directive.
        private static void StartLine(StringBuilder text, string newLine)
        {
            for (int index = text.Length - 1; index >= 0; index--)
            {
                char character = text[index];
                if (character == '\n')
                {
                    return;
                }

                if (character != ' ' && character != '\t' && character != '\r')
                {
                    text.Append(newLine);
                    return;
                }
            }
        }
    }
}
