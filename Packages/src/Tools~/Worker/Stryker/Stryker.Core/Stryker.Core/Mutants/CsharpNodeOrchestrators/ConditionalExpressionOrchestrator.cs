// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/ConditionalExpressionOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Mutants;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;
internal class ConditionalExpressionOrchestrator : MemberAccessExpressionOrchestrator<ConditionalAccessExpressionSyntax>
{

    protected override ExpressionSyntax OrchestrateChildrenMutation(ConditionalAccessExpressionSyntax node, SemanticModel semanticModel,
        MutationContext context)
    {
        var mutated = node.ReplaceNodes(node.ChildNodes(), (original, _) =>
        {
            if (original != node.WhenNotNull)
            {
                return context.Mutate(original, semanticModel);
            }
            // there must be some MemberBindingAccess in the chain, so we assume we are in a member access chain (no mutation injection)
            var subContext = context.Enter(MutationControl.MemberAccess);
            var result = subContext.Mutate(original, semanticModel);
            subContext.Leave();
            return result;

        });
        return mutated;
    }
}
