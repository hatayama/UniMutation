// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/MathMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutators;

/// <summary> Mutator Implementation for Math Mutations </summary>
public class MathMutator : MutatorBase<InvocationExpressionSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Advanced;

    /// <summary> Dictionary which maps original Math expressions to the target mutation </summary>
    private static Dictionary<MathExpression, IEnumerable<MathExpression>> KindsToMutate { get; }

    static MathMutator() => KindsToMutate = new()
    {
        [MathExpression.Acos] = new[] { MathExpression.Acosh, MathExpression.Asin, MathExpression.Atan },
        [MathExpression.Acosh] = new[] { MathExpression.Acos, MathExpression.Asinh, MathExpression.Atanh },
        [MathExpression.Asin] = new[] { MathExpression.Asinh, MathExpression.Acos, MathExpression.Atan },
        [MathExpression.Asinh] = new[] { MathExpression.Asin, MathExpression.Acosh, MathExpression.Atanh },
        [MathExpression.Atan] = new[] { MathExpression.Atanh, MathExpression.Acos, MathExpression.Asin },
        [MathExpression.Atanh] = new[] { MathExpression.Atan, MathExpression.Acosh, MathExpression.Asinh },
        [MathExpression.BitDecrement] = new[] { MathExpression.BitIncrement },
        [MathExpression.BitIncrement] = new[] { MathExpression.BitDecrement },
        [MathExpression.Ceiling] = new[] { MathExpression.Floor },
        [MathExpression.Cos] = new[] { MathExpression.Cosh, MathExpression.Sin, MathExpression.Tan },
        [MathExpression.Cosh] = new[] { MathExpression.Cos, MathExpression.Sinh, MathExpression.Tanh },
        [MathExpression.Exp] = new[] { MathExpression.Log },
        [MathExpression.Floor] = new[] { MathExpression.Ceiling },
        [MathExpression.Log] = new[] { MathExpression.Exp, MathExpression.Pow },
        [MathExpression.MaxMagnitude] = new[] { MathExpression.MinMagnitude },
        [MathExpression.MinMagnitude] = new[] { MathExpression.MaxMagnitude },
        [MathExpression.Pow] = new[] { MathExpression.Log },
        [MathExpression.ReciprocalEstimate] = new[] { MathExpression.ReciprocalSqrtEstimate },
        [MathExpression.ReciprocalSqrtEstimate] = new[] { MathExpression.ReciprocalEstimate, MathExpression.Sqrt },
        [MathExpression.Sin] = new[] { MathExpression.Sinh, MathExpression.Cos, MathExpression.Tan },
        [MathExpression.Sinh] = new[] { MathExpression.Sin, MathExpression.Cosh, MathExpression.Tanh },
        [MathExpression.Tan] = new[] { MathExpression.Tanh, MathExpression.Cos, MathExpression.Sin },
        [MathExpression.Tanh] = new[] { MathExpression.Tan, MathExpression.Cosh, MathExpression.Sinh }
    };

    /// <summary> Apply mutations to an <see cref="InvocationExpressionSyntax"/> </summary>
    public override IEnumerable<Mutation> ApplyMutations(InvocationExpressionSyntax node, SemanticModel semanticModel) => node.Expression switch
    {
        MemberAccessExpressionSyntax memberAccess => ApplyMutationsToMemberCall(node, memberAccess, semanticModel),
        IdentifierNameSyntax methodName => ApplyMutationsToDirectCall(node, methodName, semanticModel),
        _ => Array.Empty<Mutation>()
    };

    private static IEnumerable<Mutation> ApplyMutationsToMemberCall(InvocationExpressionSyntax node, MemberAccessExpressionSyntax memberAccessExpressionSyntax, SemanticModel semanticModel)
    {
        var methodNameText = memberAccessExpressionSyntax.Name.Identifier.Text;
        if (!Enum.TryParse(methodNameText, out MathExpression _))
        {
            yield break;
        }

        // Fall back to text-based check when semantic model is not available
        if (semanticModel == null)
        {
            if (memberAccessExpressionSyntax.Expression.ToString() != "Math")
            {
                yield break;
            }
        }
        else
        {
            // The called method's type, not the receiver's: the receiver Math is the type itself, whose containing type is
            // null, so checking the receiver left every Math.X call unmutated.
            var symbol = semanticModel.GetSymbolInfo(memberAccessExpressionSyntax).Symbol;
            if (symbol?.ContainingType?.ToString() != "System.Math")
            {
                yield break;
            }
        }

        foreach (var mutation in ApplyMutationsToMethod(node, memberAccessExpressionSyntax.Name))
        {
            yield return mutation;
        }
    }
    private static IEnumerable<Mutation> ApplyMutationsToDirectCall(InvocationExpressionSyntax node, IdentifierNameSyntax methodName, SemanticModel semanticModel)
    {
        var methodNameText = methodName.Identifier.Text;
        if (!Enum.TryParse(methodNameText, out MathExpression _))
        {
            yield break;
        }

        // Only check symbol when semantic model is available
        // This maintains compatibility with existing tests
        if (semanticModel != null)
        {
            var symbol = semanticModel.GetSymbolInfo(methodName).Symbol;
            if (symbol?.ContainingType?.ToString() != "System.Math")
            {
                yield break;
            }
        }

        foreach (var mutation in ApplyMutationsToMethod(node, methodName))
        {
            yield return mutation;
        }
    }
    private static IEnumerable<Mutation> ApplyMutationsToMethod(InvocationExpressionSyntax original, SimpleNameSyntax method)
    {
        if (Enum.TryParse(method.Identifier.ValueText, out MathExpression expression) &&
            KindsToMutate.TryGetValue(expression, out var replacementExpressions))
        {
            foreach (var replacementExpression in replacementExpressions)
            {
                yield return new Mutation
                {
                    DisplayName =
                        $"Math method mutation ({method.Identifier.ValueText}() to {SyntaxFactory.IdentifierName(replacementExpression.ToString())}())",
                    OriginalNode = original,
                    ReplacementNode = original.ReplaceNode(method,
                        SyntaxFactory.IdentifierName(replacementExpression.ToString())).WithCleanTrivia(),
                    Type = Mutator.Math
                };
            }
        }
    }
}

/// <summary> Enumeration for the different kinds of Math expressions </summary>
public enum MathExpression
{
    Acos,
    Acosh,
    Asin,
    Asinh,
    Atan,
    Atanh,
    BitDecrement,
    BitIncrement,
    Ceiling,
    Cos,
    Cosh,
    Exp,
    Floor,
    Log,
    MaxMagnitude,
    MinMagnitude,
    Pow,
    ReciprocalEstimate,
    ReciprocalSqrtEstimate,
    Sin,
    Sinh,
    Sqrt,
    Tan,
    Tanh
}
