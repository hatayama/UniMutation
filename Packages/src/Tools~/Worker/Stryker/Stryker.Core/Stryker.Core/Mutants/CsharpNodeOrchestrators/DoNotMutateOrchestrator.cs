// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/DoNotMutateOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using Microsoft.CodeAnalysis;
using Stryker.Core.Mutants;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

/// <summary>
/// Generic class for node types (and their children) that must not be mutated
/// </summary>
/// <typeparam name="T">SyntaxNode subtype</typeparam>
internal class DoNotMutateOrchestrator<T> : NodeSpecificOrchestrator<T, T> where T : SyntaxNode
{
    private readonly Predicate<T> _predicate;

    /// <inheritdoc />
    public override SyntaxNode Mutate(SyntaxNode node, SemanticModel semanticModel, MutationContext context) => node;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="predicate">predicate that signals when this orchestrator applies. default: apply to all node of proper type.</param>
    public DoNotMutateOrchestrator(Predicate<T> predicate = null) => _predicate = predicate ?? (_ => true);

    /// <inheritdoc />
    protected override bool CanHandle(T t) => _predicate(t);
}
