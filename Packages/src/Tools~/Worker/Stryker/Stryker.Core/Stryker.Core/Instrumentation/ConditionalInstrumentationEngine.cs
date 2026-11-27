// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Instrumentation/ConditionalInstrumentationEngine.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Helpers;

namespace Stryker.Core.Instrumentation;

/// <summary>
/// Injects a mutation controlled by a conditional operator.
/// </summary>
internal class ConditionalInstrumentationEngine : BaseEngine<ParenthesizedExpressionSyntax>
{
    /// <summary>
    /// Injects a conditional operator with the original code or the mutated one, depending on condition's result.
    /// </summary>
    /// <param name="condition">Expression for the condition.</param>
    /// <param name="original">Original code</param>
    /// <param name="mutated">Mutated code</param>
    /// <returns>A new expression containing the expected construct.</returns>
    public ParenthesizedExpressionSyntax PlaceWithConditionalExpression(ExpressionSyntax condition, ExpressionSyntax original, ExpressionSyntax mutated) =>
        SyntaxFactory.ParenthesizedExpression(
                SyntaxFactory.ConditionalExpression(
                    condition: condition,
                    // the original's trivia goes in front of the conditional only, so a directive in it is written once;
                    // the mutated copy holds the same trivia
                    whenTrue: mutated.WithoutTrivia(),
                    whenFalse: original.WithoutTrivia())).
        WithTriviaFrom(original).
        // Mark this node as a MutationConditional node. Store the MutantId in the annotation to retrace the mutant later
        WithAdditionalAnnotations(Marker);

    protected override SyntaxNode Revert(ParenthesizedExpressionSyntax parenthesized) =>
        parenthesized.Expression is ConditionalExpressionSyntax conditional
            ? conditional.WhenFalse.WithTriviaFrom(parenthesized)
            : throw new InvalidOperationException(
                $"Expected a block containing a conditional expression, found:\n{parenthesized.ToFullString()}.");

    protected override bool Erases(ParenthesizedExpressionSyntax node, Func<SyntaxNode, bool> predicate) =>
        // check if identifier is assigned on false condition and not assigned on true
        node.Expression is ConditionalExpressionSyntax conditional
            ? conditional.WhenFalse.ContainsNodeThatVerifies(predicate, false)
              && !conditional.WhenTrue.ContainsNodeThatVerifies(predicate, false)
            : throw new InvalidOperationException($"Expected a conditional expression, found:\n{node.ToFullString()}.");
}
