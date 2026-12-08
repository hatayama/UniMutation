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
    /// in a file that contains one. An expression-bodied member that needs Enter becomes a block body on the same lines.
    /// </summary>
    internal static class GuardInjector
    {
        /// <summary>
        /// Adds calls to the guards of <paramref name="switchSource"/>. Returns <paramref name="tree"/> itself when it has no
        /// pending mutant.
        /// </summary>
        public static SyntaxTree Inject(SyntaxTree tree, IReadOnlySet<int> pendingIds, SwitchSource switchSource)
        {
            SyntaxNode root = tree.GetRoot();
            if (!ContainsPending(root, pendingIds))
            {
                return tree;
            }

            string newLine = root.ToFullString().Contains("\r\n") ? "\r\n" : "\n";
            GuardRewriter rewriter = new GuardRewriter(pendingIds, switchSource, newLine);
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
            private readonly SwitchSource switchSource;
            private readonly string newLine;

            public GuardRewriter(IReadOnlySet<int> pendingIds, SwitchSource switchSource, string newLine)
            {
                this.pendingIds = pendingIds;
                this.switchSource = switchSource;
                this.newLine = newLine;
            }

            public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
            {
                MethodDeclarationSyntax visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, ReturnsValue(node.Modifiers, node.ReturnType)))
                    : visited;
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

                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, false))
                    : visited;
            }

            public override SyntaxNode? VisitDestructorDeclaration(DestructorDeclarationSyntax node)
            {
                DestructorDeclarationSyntax visited = (DestructorDeclarationSyntax)base.VisitDestructorDeclaration(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, false))
                    : visited;
            }

            public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node)
            {
                OperatorDeclarationSyntax visited = (OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, true))
                    : visited;
            }

            public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
            {
                ConversionOperatorDeclarationSyntax visited =
                    (ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, true))
                    : visited;
            }

            public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
            {
                AccessorDeclarationSyntax visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                // Only a getter has a value to return; set, init, add and remove run their expression.
                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, node.IsKind(SyntaxKind.GetAccessorDeclaration)))
                    : visited;
            }

            public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
            {
                LocalFunctionStatementSyntax visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
                if (MustEnter(node, visited.Body))
                {
                    return visited.WithBody(PrependEnter(visited.Body!));
                }

                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithBody(ToBlock(visited.ExpressionBody!, visited.SemicolonToken, ReturnsValue(node.Modifiers, node.ReturnType)))
                    : visited;
            }

            public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node)
            {
                PropertyDeclarationSyntax visited = (PropertyDeclarationSyntax)base.VisitPropertyDeclaration(node)!;
                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithAccessorList(ToGetter(visited.ExpressionBody!, visited.SemicolonToken))
                    : visited;
            }

            public override SyntaxNode? VisitIndexerDeclaration(IndexerDeclarationSyntax node)
            {
                IndexerDeclarationSyntax visited = (IndexerDeclarationSyntax)base.VisitIndexerDeclaration(node)!;
                return MustEnterExpressionBody(node, visited.ExpressionBody)
                    ? visited.WithExpressionBody(null).WithSemicolonToken(default)
                        .WithAccessorList(ToGetter(visited.ExpressionBody!, visited.SemicolonToken))
                    : visited;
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
                // Abstract and extern members have no body to put the guard in.
                return visitedBody != null && ContainsPending(original, pendingIds);
            }

            private bool MustEnterExpressionBody(SyntaxNode original, ArrowExpressionClauseSyntax? visitedExpressionBody)
            {
                return visitedExpressionBody != null && ContainsPending(original, pendingIds);
            }

            // The same rule as Stryker uses for the default return it adds: a method returns a value unless it is void,
            // and an async method does when its return type has type arguments, so a task-like type of the user's own is
            // handled like Task and ValueTask.
            private static bool ReturnsValue(SyntaxTokenList modifiers, TypeSyntax returnType)
            {
                if (modifiers.Any(SyntaxKind.AsyncKeyword))
                {
                    return returnType.DescendantNodesAndSelf().OfType<GenericNameSyntax>().Any();
                }

                return !(returnType is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword));
            }

            // "=> expression;" becomes "{ Enter(); return expression; }" on the same lines: the arrow's own trivia
            // stays where the arrow was, and what followed the semicolon (a comment, the line break) follows the brace.
            private BlockSyntax ToBlock(ArrowExpressionClauseSyntax arrow, SyntaxToken semicolon, bool returnsValue)
            {
                return OneLineBlock(arrow, Body(arrow.Expression, semicolon, returnsValue))
                    .WithLeadingTrivia(arrow.GetLeadingTrivia())
                    .WithTrailingTrivia(semicolon.TrailingTrivia);
            }

            // "=> expression;" of a property or an indexer becomes "{ get { Enter(); return expression; } }".
            private AccessorListSyntax ToGetter(ArrowExpressionClauseSyntax arrow, SyntaxToken semicolon)
            {
                AccessorDeclarationSyntax getter = SyntaxFactory.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                    .WithKeyword(SyntaxFactory.Token(SyntaxKind.GetKeyword).WithTrailingTrivia(SyntaxFactory.Space))
                    .WithBody(OneLineBlock(arrow, Body(arrow.Expression, semicolon, true)).WithTrailingTrivia(SyntaxFactory.Space));
                return SyntaxFactory.AccessorList(
                        SyntaxFactory.Token(arrow.GetLeadingTrivia(), SyntaxKind.OpenBraceToken, SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                        SyntaxFactory.SingletonList(getter),
                        SyntaxFactory.Token(SyntaxKind.CloseBraceToken).WithTrailingTrivia(semicolon.TrailingTrivia));
            }

            // "{ Enter(); statement }" where Enter keeps the arrow's trailing trivia, so an expression that started the
            // next line still does.
            private BlockSyntax OneLineBlock(ArrowExpressionClauseSyntax arrow, StatementSyntax statement)
            {
                StatementSyntax enter = SyntaxFactory.ParseStatement(switchSource.EnterStatement)
                    .WithTrailingTrivia(arrow.ArrowToken.TrailingTrivia);
                return SyntaxFactory.Block(
                    SyntaxFactory.Token(SyntaxKind.OpenBraceToken).WithTrailingTrivia(SyntaxFactory.Space),
                    SyntaxFactory.List(new[] { enter, statement.WithTrailingTrivia(SyntaxFactory.Space) }),
                    SyntaxFactory.Token(SyntaxKind.CloseBraceToken));
            }

            // The statement ends with the member's semicolon and what is in front of it, such as an #endif that closes
            // a directive in the expression; what follows the semicolon follows the block instead.
            private static StatementSyntax Body(ExpressionSyntax expression, SyntaxToken memberSemicolon, bool returnsValue)
            {
                SyntaxToken semicolon = SyntaxFactory.Token(memberSemicolon.LeadingTrivia, SyntaxKind.SemicolonToken, SyntaxFactory.TriviaList());
                // "return throw" is not C#, so a throw expression becomes a throw statement whatever the member returns.
                if (expression is ThrowExpressionSyntax thrown)
                {
                    return SyntaxFactory.ThrowStatement(thrown.ThrowKeyword, thrown.Expression, semicolon);
                }

                // A ref return is a ref expression here, which a return statement takes as it is. The expression's
                // indentation goes before "return", for an expression that starts its own line.
                return returnsValue
                    ? SyntaxFactory.ReturnStatement(
                        SyntaxFactory.Token(expression.GetLeadingTrivia(), SyntaxKind.ReturnKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                        expression.WithoutLeadingTrivia(),
                        semicolon)
                    : SyntaxFactory.ExpressionStatement(expression, semicolon);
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
                return Prepend(body, switchSource.EnterStatement);
            }

            private BlockSyntax PrependLoopTick(StatementSyntax body)
            {
                if (body is BlockSyntax block)
                {
                    return Prepend(block, switchSource.LoopTickStatement);
                }

                // A directive must start its own line, so a body that begins with one goes below the guard.
                SyntaxTrivia separator = body.GetLeadingTrivia().Any(trivia => trivia.IsDirective)
                    ? SyntaxFactory.EndOfLine(newLine)
                    : SyntaxFactory.Space;
                StatementSyntax guard = SyntaxFactory.ParseStatement(switchSource.LoopTickStatement)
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
