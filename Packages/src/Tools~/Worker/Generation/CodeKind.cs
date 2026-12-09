using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Tells from the node a mutant replaces what kind of code it changes, one of the values of <see cref="MutantKind"/>.
    /// </summary>
    internal static class CodeKind
    {
        public static string Of(SyntaxNode original, Mutator mutator)
        {
            // The body of a lambda is left out: emptying it changes a part of the method that holds it.
            if (mutator == Mutator.Block && original is BlockSyntax
                && original.Parent is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return MutantKind.WholeBody;
            }

            StatementSyntax? statement = original.AncestorsAndSelf().OfType<StatementSyntax>().FirstOrDefault();
            if (statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation } && IsAssert(invocation.Expression))
            {
                return MutantKind.Precondition;
            }

            // Only the condition: emptying the block that throws removes the check, which a test of the check detects.
            if (statement is IfStatementSyntax { Else: null } guard && guard.Condition.Span.Contains(original.Span) && OnlyThrows(guard.Statement))
            {
                return MutantKind.Precondition;
            }

            return MutantKind.Other;
        }

        // By name, as the mutated code need not reference the assembly of the assert: Debug.Assert, Trace.Assert, and the
        // methods of a class named Assert.
        private static bool IsAssert(ExpressionSyntax called)
        {
            return called switch
            {
                SimpleNameSyntax name => name.Identifier.Text == "Assert",
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text == "Assert" || RightmostName(access.Expression) == "Assert",
                _ => false,
            };
        }

        private static string RightmostName(ExpressionSyntax expression)
        {
            return expression switch
            {
                SimpleNameSyntax name => name.Identifier.Text,
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
                _ => "",
            };
        }

        private static bool OnlyThrows(StatementSyntax statement)
        {
            return statement is ThrowStatementSyntax
                || statement is BlockSyntax { Statements: { Count: 1 } statements } && statements[0] is ThrowStatementSyntax;
        }
    }
}
