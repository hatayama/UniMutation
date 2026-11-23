// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/BlockOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

/// <summary>
/// Orchestrate mutations for syntax block
/// </summary>
internal class BlockOrchestrator : NodeSpecificOrchestrator<BlockSyntax, BlockSyntax>
{
    /// <inheritdoc/>
    /// <remarks>Ensure we return a block after mutants are injected.</remarks>
    protected override BlockSyntax InjectMutations(BlockSyntax sourceNode, BlockSyntax targetNode, SemanticModel semanticModel, MutationContext context) =>
        context.InjectMutations(targetNode, sourceNode);

    protected override MutationContext PrepareContext(BlockSyntax node, MutationContext context) => base.PrepareContext(node, context.Enter(MutationControl.Block));

    protected override void RestoreContext(MutationContext context) => base.RestoreContext(context.Leave());
}
