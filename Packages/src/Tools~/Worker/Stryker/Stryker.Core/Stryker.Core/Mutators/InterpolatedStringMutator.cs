// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/InterpolatedStringMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

public class InterpolatedStringMutator : MutatorBase<InterpolatedStringExpressionSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Standard;

    public override IEnumerable<Mutation> ApplyMutations(InterpolatedStringExpressionSyntax node, SemanticModel semanticModel)
    {
        if (node.Contents.Any())
        {
            yield return new Mutation
            {
                OriginalNode = node,
                ReplacementNode = CreateEmptyInterpolatedString().WithCleanTriviaFrom(node),
                DisplayName = @"String mutation",
                Type = Mutator.String
            };
        }
    }

    private SyntaxNode CreateEmptyInterpolatedString()
    {
        var opening = SyntaxFactory.Token(SyntaxKind.InterpolatedStringStartToken);
        var closing = SyntaxFactory.Token(SyntaxKind.InterpolatedStringEndToken);
        var emptyText = new SyntaxList<InterpolatedStringContentSyntax>
        {
            SyntaxFactory.InterpolatedStringText()
        };
        return SyntaxFactory.InterpolatedStringExpression(opening, emptyText, closing);
    }
}
