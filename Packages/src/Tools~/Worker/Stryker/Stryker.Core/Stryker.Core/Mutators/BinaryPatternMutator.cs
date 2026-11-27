// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/BinaryPatternMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

public class BinaryPatternMutator : MutatorBase<BinaryPatternSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Basic;

    private Dictionary<SyntaxKind, IEnumerable<SyntaxKind>> KindsToMutate { get; } = new()
    {
        [SyntaxKind.OrPattern] = new[] { SyntaxKind.AndPattern },
        [SyntaxKind.AndPattern] = new[] { SyntaxKind.OrPattern },
    };

    public override IEnumerable<Mutation> ApplyMutations(BinaryPatternSyntax node, SemanticModel semanticModel)
    {
        if (!KindsToMutate.TryGetValue(node.Kind(), out var mutations))
        {
            yield break;
        }

        foreach (var mutation in mutations)
        {
            // can't use the update method here, because roslyn implementation is broken
            var replacementNode = SyntaxFactory.BinaryPattern(mutation, GroupedOperand(node.Left.WithCleanTrivia()), GroupedOperand(node.Right.WithCleanTrivia()));
            replacementNode = replacementNode.WithOperatorToken(replacementNode.OperatorToken.WithCleanTriviaFrom(node.OperatorToken));
            yield return new()
            {
                OriginalNode = node,
                ReplacementNode = InParenthesesWhen(replacementNode, node.Parent is BinaryPatternSyntax),
                DisplayName = "Logical mutation",
                Type = Mutator.Logical
            };
        }

    }

    // UniMutation: the replacement is written as text and must read back as the same tree. "and" binds tighter than
    // "or", so with the operator changed, an operand or a parent that is itself an "and"/"or" pattern could group
    // with its neighbour instead; parentheses keep each one together.
    private static PatternSyntax GroupedOperand(PatternSyntax operand) => InParenthesesWhen(operand, operand is BinaryPatternSyntax);

    private static PatternSyntax InParenthesesWhen(PatternSyntax pattern, bool needed) =>
        needed ? SyntaxFactory.ParenthesizedPattern(pattern.WithoutTrivia()).WithTriviaFrom(pattern) : pattern;
}
