// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Instrumentation/EndingReturnEngine.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Helpers;

namespace Stryker.Core.Instrumentation;

/// <summary>
/// Injects 'return default(...)' statement at the end of a method
/// </summary>
internal class EndingReturnEngine : BaseEngine<BlockSyntax>
{
    public BlockSyntax InjectReturn(BlockSyntax block, TypeSyntax type)
    {
        // if we had no body or the last statement is a return, no need to add one, or this is an iterator method
        if (block == null
            || block.Statements.Count == 0
            || block.Statements.Last().IsKind(SyntaxKind.ReturnStatement)
            || block.Statements.Last().IsKind(SyntaxKind.ThrowStatement)
            || type.IsVoid()
            || block.ScanChildStatements(x => x.IsKind(SyntaxKind.YieldReturnStatement) || x.IsKind(SyntaxKind.YieldBreakStatement))
            || !block.ScanChildStatements(x => x.IsKind(SyntaxKind.ReturnStatement)))
        {
            return block;
        }

        var ending = SyntaxFactory.ReturnStatement(type == null ?
            SyntaxFactory.LiteralExpression(SyntaxKind.DefaultLiteralExpression).WithLeadingTrivia(SyntaxFactory.Space)
            : type.BuildDefaultExpression());
        if (block.CloseBraceToken.LeadingTrivia.Any(trivia => trivia.IsDirective))
        {
            // a directive in front of the closing brace has to start its line, so the return ends its line before it
            ending = ending.WithTrailingTrivia(SyntaxFactory.EndOfLine(block.ToFullString().Contains("\r\n") ? "\r\n" : "\n"));
        }

        block = block.AddStatements(ending).WithAdditionalAnnotations(Marker);

        return block;
    }

    protected override SyntaxNode Revert(BlockSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return node.Statements.Last().IsKind(SyntaxKind.ReturnStatement) ? node.WithStatements(node.Statements.Remove(node.Statements.Last())).WithoutAnnotations(Marker)
            : throw new InvalidOperationException($"No return at the end of: {node}");
    }

    // cannot erase an assignment
    protected override bool Erases(BlockSyntax node, Func<SyntaxNode, bool> predicate) => false;
}
