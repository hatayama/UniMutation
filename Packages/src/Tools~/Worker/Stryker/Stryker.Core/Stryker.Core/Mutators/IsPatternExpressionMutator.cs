// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/IsPatternExpressionMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

/// <summary> Mutator implementation for is expression</summary>
public class IsPatternExpressionMutator : MutatorBase<IsPatternExpressionSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Basic;

    /// <summary>
    /// Apply mutations to all <see cref="PatternSyntax"/> inside an <see cref="IsPatternExpressionSyntax"/>.
    /// Apply mutations to the root pattern.
    /// </summary>
    public override IEnumerable<Mutation> ApplyMutations(IsPatternExpressionSyntax node, SemanticModel semanticModel)
    {
        yield return ReverseRootPattern(node);
    }

    // UniMutation: the replacement is written as text and must read back as the same tree. Without "not", the parser
    // reads "x is T" as the older is-type check rather than a pattern, so that replacement is parsed again to take the
    // shape the parser gives it. A "not" put in front of an "and"/"or" pattern would bind to its left operand only,
    // so that pattern goes in parentheses.
    private static Mutation ReverseRootPattern(IsPatternExpressionSyntax node) => node.Pattern switch
    {
        UnaryPatternSyntax notPattern => new Mutation
        {
            OriginalNode = node,
            ReplacementNode = SyntaxFactory.ParseExpression(node.WithCleanTrivia().WithPattern(notPattern.WithCleanTrivia().Pattern).ToFullString()),
            Type = Mutator.Equality,
            DisplayName = "Equality mutation"
        },
        BinaryPatternSyntax binaryPattern => new Mutation
        {
            OriginalNode = node,
            ReplacementNode = node.WithCleanTrivia().WithPattern(SyntaxFactory.UnaryPattern(
                SyntaxFactory.ParenthesizedPattern(binaryPattern.WithoutTrivia()).WithLeadingTrivia(SyntaxFactory.Space))),
            Type = Mutator.Equality,
            DisplayName = "Equality mutation"
        },
        _ => new Mutation
        {
            OriginalNode = node,
            ReplacementNode = node.WithCleanTrivia().WithPattern(SyntaxFactory.UnaryPattern(node.Pattern.WithLeadingTrivia(SyntaxFactory.Space).WithoutTrailingTrivia())),
            Type = Mutator.Equality,
            DisplayName = "Equality mutation"
        }
    };
}
