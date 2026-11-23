// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/PostfixUnaryMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

public class PostfixUnaryMutator : MutatorBase<PostfixUnaryExpressionSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Standard;

    public override IEnumerable<Mutation> ApplyMutations(PostfixUnaryExpressionSyntax node, SemanticModel semanticModel)
    {
        var unaryKind = node.Kind();
        SyntaxKind newKind;
        if (unaryKind == SyntaxKind.PostIncrementExpression)
        {
            newKind = SyntaxKind.PostDecrementExpression;
        }
        else if (unaryKind == SyntaxKind.PostDecrementExpression)
        {
            newKind = SyntaxKind.PostIncrementExpression;
        }
        else
        {
            yield break;
        }

        yield return new Mutation
        {
            OriginalNode = node,
            ReplacementNode = SyntaxFactory.PostfixUnaryExpression(newKind, node.Operand.WithCleanTrivia()),
            DisplayName = $"{unaryKind} to {newKind} mutation",
            Type = Mutator.Update
        };
    }
}
