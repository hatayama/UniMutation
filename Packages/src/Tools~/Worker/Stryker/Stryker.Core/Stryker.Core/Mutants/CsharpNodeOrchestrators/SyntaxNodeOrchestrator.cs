// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/SyntaxNodeOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

/// <summary>
/// This is the default orchestrator: it does not mutate the node, but it will orchestrate the mutations of its children.
/// </summary>
internal class SyntaxNodeOrchestrator : NodeSpecificOrchestrator<SyntaxNode, SyntaxNode>
{
    // we don't mutate this node
    protected override IEnumerable<Mutant> GenerateMutationForNode(SyntaxNode node, SemanticModel semanticModel, MutationContext context) => Array.Empty<Mutant>();
}
