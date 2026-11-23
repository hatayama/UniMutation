using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Mutants;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Adds the switch's guards to mutated code so a mutant that loops or recurses forever is stopped in-process:
    /// Enter at the start of each member that contains a pending mutant, and LoopTick at the start of every loop body
    /// in a file that contains one.
    /// </summary>
    internal static class GuardInjector
    {
        /// <summary>
        /// Returns <paramref name="tree"/> itself when it has no pending mutant.
        /// </summary>
        public static SyntaxTree Inject(SyntaxTree tree, IReadOnlySet<int> pendingIds)
        {
            SyntaxNode root = tree.GetRoot();
            if (!ContainsPending(root, pendingIds))
            {
                return tree;
            }

            string newLine = root.ToFullString().Contains("\r\n") ? "\r\n" : "\n";
            GuardRewriter rewriter = new GuardRewriter(pendingIds, newLine);
            return tree.WithRootAndOptions(rewriter.Visit(root), tree.Options);
        }

        private static bool ContainsPending(SyntaxNode node, IReadOnlySet<int> pendingIds)
        {
            return MutantPlacer.GetAllMutations(node)
                .Any(entry => entry.mutantInfo.Id.HasValue && pendingIds.Contains(entry.mutantInfo.Id.Value));
        }

        private sealed class GuardRewriter : CSharpSyntaxRewriter
        {
            private readonly IReadOnlySet<int> pendingIds;
            private readonly string newLine;

            public GuardRewriter(IReadOnlySet<int> pendingIds, string newLine)
            {
                this.pendingIds = pendingIds;
                this.newLine = newLine;
            }

            public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
            {
                MethodDeclarationSyntax visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
            {
                ConstructorDeclarationSyntax visited = (ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!;
                // A guard exception in a static constructor would break the type's initialization for every later
                // mutant, so static constructors never get Enter.
                if (node.Modifiers.Any(SyntaxKind.StaticKeyword))
                {
                    return visited;
                }

                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitDestructorDeclaration(DestructorDeclarationSyntax node)
            {
                DestructorDeclarationSyntax visited = (DestructorDeclarationSyntax)base.VisitDestructorDeclaration(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node)
            {
                OperatorDeclarationSyntax visited = (OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
            {
                ConversionOperatorDeclarationSyntax visited =
                    (ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
            {
                AccessorDeclarationSyntax visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
            {
                LocalFunctionStatementSyntax visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
                return MustEnter(node, visited.Body) ? visited.WithBody(PrependEnter(visited.Body!)) : visited;
            }

            public override SyntaxNode? VisitForStatement(ForStatementSyntax node)
            {
                ForStatementSyntax visited = (ForStatementSyntax)base.VisitForStatement(node)!;
                return RunsDuringTypeInitialization(node) ? visited : visited.WithStatement(PrependLoopTick(visited.Statement));
            }

            public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node)
            {
                ForEachStatementSyntax visited = (ForEachStatementSyntax)base.VisitForEachStatement(node)!;
                return RunsDuringTypeInitialization(node) ? visited : visited.WithStatement(PrependLoopTick(visited.Statement));
            }

            public override SyntaxNode? VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
            {
                ForEachVariableStatementSyntax visited = (ForEachVariableStatementSyntax)base.VisitForEachVariableStatement(node)!;
                return RunsDuringTypeInitialization(node) ? visited : visited.WithStatement(PrependLoopTick(visited.Statement));
            }

            public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node)
            {
                WhileStatementSyntax visited = (WhileStatementSyntax)base.VisitWhileStatement(node)!;
                return RunsDuringTypeInitialization(node) ? visited : visited.WithStatement(PrependLoopTick(visited.Statement));
            }

            public override SyntaxNode? VisitDoStatement(DoStatementSyntax node)
            {
                DoStatementSyntax visited = (DoStatementSyntax)base.VisitDoStatement(node)!;
                return RunsDuringTypeInitialization(node) ? visited : visited.WithStatement(PrependLoopTick(visited.Statement));
            }

            // Looks at the original node: the visited one is rebuilt, but the mutant annotations are the same.
            private bool MustEnter(SyntaxNode original, BlockSyntax? visitedBody)
            {
                // Expression bodies, abstract and extern members have no block to put the guard in.
                return visitedBody != null && ContainsPending(original, pendingIds);
            }

            // Code that runs while the type initializes runs once; a guard exception there would break the type
            // for every later mutant.
            private static bool RunsDuringTypeInitialization(SyntaxNode node)
            {
                foreach (SyntaxNode ancestor in node.Ancestors())
                {
                    switch (ancestor)
                    {
                        case ConstructorDeclarationSyntax constructor when constructor.Modifiers.Any(SyntaxKind.StaticKeyword):
                        case FieldDeclarationSyntax field when field.Modifiers.Any(SyntaxKind.StaticKeyword):
                        case PropertyDeclarationSyntax property when property.Modifiers.Any(SyntaxKind.StaticKeyword) &&
                            property.Initializer != null && node.Ancestors().Contains(property.Initializer):
                            return true;
                    }
                }

                return false;
            }

            private BlockSyntax PrependEnter(BlockSyntax body)
            {
                return Prepend(body, SwitchSource.EnterStatement);
            }

            private BlockSyntax PrependLoopTick(StatementSyntax body)
            {
                if (body is BlockSyntax block)
                {
                    return Prepend(block, SwitchSource.LoopTickStatement);
                }

                // A directive must start its own line, so a body that begins with one goes below the guard.
                SyntaxTrivia separator = body.GetLeadingTrivia().Any(trivia => trivia.IsDirective)
                    ? SyntaxFactory.EndOfLine(newLine)
                    : SyntaxFactory.Space;
                StatementSyntax guard = SyntaxFactory.ParseStatement(SwitchSource.LoopTickStatement)
                    .WithLeadingTrivia(SyntaxFactory.Space)
                    .WithTrailingTrivia(separator);
                // The body's trailing trivia (its line break, a comment) moves behind the closing brace, so the brace
                // stays on the body's line instead of sharing the next line with a directive.
                SyntaxToken closeBrace = SyntaxFactory.Token(SyntaxKind.CloseBraceToken)
                    .WithLeadingTrivia(SyntaxFactory.Space)
                    .WithTrailingTrivia(body.GetTrailingTrivia());
                return SyntaxFactory.Block(guard, body.WithoutTrailingTrivia()).WithCloseBraceToken(closeBrace);
            }

            // The guard goes right after the opening brace with only the first statement's indentation. The rest of
            // that statement's leading trivia (comments, #region, #if) stays with it; copying it would duplicate
            // directives and break the text when it is parsed again.
            private BlockSyntax Prepend(BlockSyntax block, string statementText)
            {
                StatementSyntax guard = SyntaxFactory.ParseStatement(statementText);
                if (!block.OpenBraceToken.TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia))
                {
                    guard = guard.WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space);
                    return block.WithStatements(block.Statements.Insert(0, guard));
                }

                SyntaxTriviaList indentation = block.Statements.Count > 0
                    ? Indentation(block.Statements[0].GetLeadingTrivia())
                    : SyntaxFactory.TriviaList(SyntaxFactory.Space);
                guard = guard.WithLeadingTrivia(indentation).WithTrailingTrivia(SyntaxFactory.EndOfLine(newLine));
                return block.WithStatements(block.Statements.Insert(0, guard));
            }

            // The whitespace that directly precedes the statement on its own line.
            private static SyntaxTriviaList Indentation(SyntaxTriviaList leadingTrivia)
            {
                List<SyntaxTrivia> whitespace = leadingTrivia
                    .Reverse()
                    .TakeWhile(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                    .Reverse()
                    .ToList();
                return SyntaxFactory.TriviaList(whitespace);
            }
        }
    }
}
