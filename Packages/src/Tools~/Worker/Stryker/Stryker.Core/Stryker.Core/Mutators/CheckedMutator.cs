// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutators/CheckedMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Abstractions;
using Stryker.Core.Helpers;
using System.Collections.Generic;

namespace Stryker.Core.Mutators;

public class CheckedMutator : MutatorBase<CheckedExpressionSyntax>
{
    public override MutationLevel MutationLevel => MutationLevel.Standard;

    public override IEnumerable<Mutation> ApplyMutations(CheckedExpressionSyntax node, SemanticModel semanticModel)
    {
        if (node.Kind() == SyntaxKind.CheckedExpression)
        {
            yield return new Mutation()
            {
                OriginalNode = node,
                ReplacementNode = node.Expression.WithCleanTrivia(),
                DisplayName = "Remove checked expression",
                Type = Mutator.Checked
            };
        }
    }
}
