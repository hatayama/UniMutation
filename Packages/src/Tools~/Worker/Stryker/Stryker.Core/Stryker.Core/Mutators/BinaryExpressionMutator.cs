// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/BinaryExpressionMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

public class BinaryExpressionMutator : MutatorBase<BinaryExpressionSyntax>
{
    private readonly struct MutationData
    {
        public readonly Mutator Mutator;
        public readonly IEnumerable<SyntaxKind> KindsToMutate;

        public MutationData(Mutator mutator, params SyntaxKind[] kindsToMutate)
        {
            Mutator = mutator;
            KindsToMutate = kindsToMutate;
        }
    }

    private static readonly Dictionary<SyntaxKind, MutationData> _kindsToMutate = new()
    {
        { SyntaxKind.SubtractExpression, new MutationData(Mutator.Arithmetic, SyntaxKind.AddExpression) },
        { SyntaxKind.AddExpression, new MutationData(Mutator.Arithmetic, SyntaxKind.SubtractExpression) },
        { SyntaxKind.MultiplyExpression, new MutationData(Mutator.Arithmetic, SyntaxKind.DivideExpression) },
        { SyntaxKind.DivideExpression, new MutationData(Mutator.Arithmetic, SyntaxKind.MultiplyExpression) },
        { SyntaxKind.ModuloExpression, new MutationData(Mutator.Arithmetic, SyntaxKind.MultiplyExpression) },
        { SyntaxKind.GreaterThanExpression, new MutationData(Mutator.Equality, SyntaxKind.LessThanExpression, SyntaxKind.GreaterThanOrEqualExpression) },
        { SyntaxKind.LessThanExpression, new MutationData(Mutator.Equality, SyntaxKind.GreaterThanExpression, SyntaxKind.LessThanOrEqualExpression) },
        { SyntaxKind.GreaterThanOrEqualExpression, new MutationData(Mutator.Equality, SyntaxKind.LessThanExpression, SyntaxKind.GreaterThanExpression) },
        { SyntaxKind.LessThanOrEqualExpression, new MutationData(Mutator.Equality, SyntaxKind.GreaterThanExpression, SyntaxKind.LessThanExpression) },
        { SyntaxKind.EqualsExpression, new MutationData(Mutator.Equality, SyntaxKind.NotEqualsExpression) },
        { SyntaxKind.NotEqualsExpression, new MutationData(Mutator.Equality, SyntaxKind.EqualsExpression) },
        { SyntaxKind.LogicalAndExpression, new MutationData(Mutator.Logical, SyntaxKind.LogicalOrExpression) },
        { SyntaxKind.LogicalOrExpression, new MutationData(Mutator.Logical, SyntaxKind.LogicalAndExpression) },
        { SyntaxKind.LeftShiftExpression, new MutationData(Mutator.Bitwise, SyntaxKind.RightShiftExpression, SyntaxKind.UnsignedRightShiftExpression) },
        { SyntaxKind.RightShiftExpression, new MutationData(Mutator.Bitwise, SyntaxKind.LeftShiftExpression, SyntaxKind.UnsignedRightShiftExpression) },
        { SyntaxKind.BitwiseOrExpression, new MutationData(Mutator.Bitwise, SyntaxKind.BitwiseAndExpression) },
        { SyntaxKind.BitwiseAndExpression, new MutationData(Mutator.Bitwise, SyntaxKind.BitwiseOrExpression) },
        { SyntaxKind.UnsignedRightShiftExpression, new MutationData(Mutator.Bitwise, SyntaxKind.LeftShiftExpression, SyntaxKind.RightShiftExpression) },
    };

    public override MutationLevel MutationLevel => MutationLevel.Basic;

    public override IEnumerable<Mutation> ApplyMutations(BinaryExpressionSyntax node, SemanticModel semanticModel)
    {
        // skip string additions
        if (node.Kind() == SyntaxKind.AddExpression && (node.Left.IsAStringExpression() || node.Right.IsAStringExpression()))
        {
            yield break;
        }

        if (_kindsToMutate.TryGetValue(node.Kind(), out var mutationData))
        {
            foreach (var mutationKind in mutationData.KindsToMutate)
            {
                var replacementNode = Binary(mutationKind, node.Left.WithCleanTrivia(), node.Right.WithCleanTrivia());
                // make sure the trivia stays in place for displaying
                replacementNode = replacementNode.WithOperatorToken(replacementNode.OperatorToken.WithCleanTriviaFrom(node.OperatorToken));
                yield return new Mutation()
                {
                    OriginalNode = node,
                    ReplacementNode = GroupedInParent(node, replacementNode),
                    DisplayName = $"{mutationData.Mutator} mutation",
                    Type = mutationData.Mutator
                };
            }
        }
        else if (node.Kind() == SyntaxKind.ExclusiveOrExpression)
        {
            // Place both a logical and an integral mutation. Only one will compile, the other will be removed. See: https://github.com/stryker-mutator/stryker-net/issues/664
            yield return GetLogicalMutation(node);
            yield return GetIntegralMutation(node);
        }
    }

    private static Mutation GetLogicalMutation(BinaryExpressionSyntax node)
    {
        var replacementNode = Binary(SyntaxKind.EqualsExpression, node.Left.WithCleanTrivia(), node.Right.WithCleanTrivia());
        replacementNode = replacementNode.WithOperatorToken(replacementNode.OperatorToken.WithCleanTriviaFrom(node.OperatorToken));

        return new Mutation
        {
            OriginalNode = node,
            ReplacementNode = replacementNode,
            DisplayName = "Logical mutation",
            Type = Mutator.Logical
        };
    }

    private static Mutation GetIntegralMutation(ExpressionSyntax node)
    {
        var replacementNode = SyntaxFactory.PrefixUnaryExpression(SyntaxKind.BitwiseNotExpression, SyntaxFactory.ParenthesizedExpression(node));

        return new Mutation
        {
            OriginalNode = node,
            ReplacementNode = replacementNode,
            DisplayName = "Bitwise mutation",
            Type = Mutator.Bitwise
        };
    }

    // UniMutation writes the mutated tree out as text, and the text is what Unity compiles. A new operator that
    // binds differently from the original would make the parser regroup the original operands ("a || b || c" with
    // its last "||" turned into "&&" reads back as "a || (b && c)"), so the operand that binds looser than the new
    // operator is put in parentheses. Every mutated operator is left-associative, so the right operand also needs
    // them at the same precedence.
    private static BinaryExpressionSyntax Binary(SyntaxKind kind, ExpressionSyntax left, ExpressionSyntax right)
    {
        var precedence = Precedence(kind);
        var groupedLeft = Precedence(left.Kind()) < precedence ? Parenthesize(left) : left;
        var groupedRight = Precedence(right.Kind()) <= precedence ? Parenthesize(right) : right;
        return SyntaxFactory.BinaryExpression(kind, groupedLeft, groupedRight);
    }

    // UniMutation: a replacement that binds looser than the original, such as || for && or | for &, can group with
    // the operator around it once written as text. A mutant switched inside the expression is in parentheses anyway,
    // but one switched at the statement level (its operands declare a variable) is not, so it gets them here.
    private static ExpressionSyntax GroupedInParent(BinaryExpressionSyntax original, BinaryExpressionSyntax replacement)
    {
        if (original.Parent is not BinaryExpressionSyntax parent)
        {
            return replacement;
        }

        var precedence = Precedence(replacement.Kind());
        var parentPrecedence = Precedence(parent.Kind());
        var groups = parent.Left == original ? precedence < parentPrecedence : precedence <= parentPrecedence;
        return groups ? Parenthesize(replacement) : replacement;
    }

    // The operand's surrounding whitespace goes outside the parentheses, so "a || b " becomes "(a || b) ".
    private static ExpressionSyntax Parenthesize(ExpressionSyntax operand)
        => SyntaxFactory.ParenthesizedExpression(operand.WithoutTrivia()).WithTriviaFrom(operand);

    // Operator precedence of C#, higher binds tighter. Expressions that are not operators listed here (names,
    // literals, calls, unary, range and switch expressions, parenthesized expressions) bind tighter than any binary
    // operator; those that bind looser than all of them (conditional, assignment, lambda, throw, query) get the lowest.
    private static int Precedence(SyntaxKind kind)
    {
        switch (kind)
        {
            case SyntaxKind.MultiplyExpression:
            case SyntaxKind.DivideExpression:
            case SyntaxKind.ModuloExpression:
                return 13;
            case SyntaxKind.AddExpression:
            case SyntaxKind.SubtractExpression:
                return 12;
            case SyntaxKind.LeftShiftExpression:
            case SyntaxKind.RightShiftExpression:
            case SyntaxKind.UnsignedRightShiftExpression:
                return 11;
            case SyntaxKind.LessThanExpression:
            case SyntaxKind.LessThanOrEqualExpression:
            case SyntaxKind.GreaterThanExpression:
            case SyntaxKind.GreaterThanOrEqualExpression:
            case SyntaxKind.IsExpression:
            case SyntaxKind.AsExpression:
            case SyntaxKind.IsPatternExpression:
                return 10;
            case SyntaxKind.EqualsExpression:
            case SyntaxKind.NotEqualsExpression:
                return 9;
            case SyntaxKind.BitwiseAndExpression:
                return 8;
            case SyntaxKind.ExclusiveOrExpression:
                return 7;
            case SyntaxKind.BitwiseOrExpression:
                return 6;
            case SyntaxKind.LogicalAndExpression:
                return 5;
            case SyntaxKind.LogicalOrExpression:
                return 4;
            case SyntaxKind.CoalesceExpression:
                return 3;
            case SyntaxKind.ConditionalExpression:
                return 2;
            case SyntaxKind.SimpleAssignmentExpression:
            case SyntaxKind.AddAssignmentExpression:
            case SyntaxKind.SubtractAssignmentExpression:
            case SyntaxKind.MultiplyAssignmentExpression:
            case SyntaxKind.DivideAssignmentExpression:
            case SyntaxKind.ModuloAssignmentExpression:
            case SyntaxKind.AndAssignmentExpression:
            case SyntaxKind.ExclusiveOrAssignmentExpression:
            case SyntaxKind.OrAssignmentExpression:
            case SyntaxKind.LeftShiftAssignmentExpression:
            case SyntaxKind.RightShiftAssignmentExpression:
            case SyntaxKind.UnsignedRightShiftAssignmentExpression:
            case SyntaxKind.CoalesceAssignmentExpression:
            case SyntaxKind.SimpleLambdaExpression:
            case SyntaxKind.ParenthesizedLambdaExpression:
            case SyntaxKind.AnonymousMethodExpression:
            case SyntaxKind.ThrowExpression:
            case SyntaxKind.QueryExpression:
                return 1;
            default:
                return int.MaxValue;
        }
    }
}
