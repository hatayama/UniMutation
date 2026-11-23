// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/RelationalPatternMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

public class RelationalPatternMutator : MutatorBase<RelationalPatternSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Basic;

    private Dictionary<SyntaxKind, IEnumerable<SyntaxKind>> KindsToMutate { get; } = new()
    {
        [SyntaxKind.LessThanEqualsToken] = new[] { SyntaxKind.GreaterThanToken, SyntaxKind.LessThanToken },
        [SyntaxKind.GreaterThanEqualsToken] = new[] { SyntaxKind.GreaterThanToken, SyntaxKind.LessThanToken },
        [SyntaxKind.LessThanToken] = new[] { SyntaxKind.GreaterThanToken, SyntaxKind.LessThanEqualsToken },
        [SyntaxKind.GreaterThanToken] = new[] { SyntaxKind.LessThanToken, SyntaxKind.GreaterThanEqualsToken }
    };

    public override IEnumerable<Mutation> ApplyMutations(RelationalPatternSyntax node, SemanticModel semanticModel)
    {
        if (!KindsToMutate.TryGetValue(node.OperatorToken.Kind(), out var mutations))
        {
            yield break;
        }

        foreach (var mutation in mutations)
        {
            yield return new()
            {
                OriginalNode = node,
                ReplacementNode = node.WithOperatorToken(SyntaxFactory.Token(mutation).WithCleanTriviaFrom(node.OperatorToken)).WithCleanTrivia(),
                DisplayName = "Equality mutation",
                Type = Mutator.Equality
            };
        }
    }
}
