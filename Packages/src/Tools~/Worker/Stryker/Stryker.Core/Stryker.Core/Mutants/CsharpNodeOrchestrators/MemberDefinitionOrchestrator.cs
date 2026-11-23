// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/MemberDefinitionOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Stryker.Core.Mutants;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

/// <summary>
/// Base class for node types (and their children) that are member definitions
/// </summary>
/// <typeparam name="T">Syntax node type. (not restricted to MemberDefinitionSyntax)</typeparam>
internal class MemberDefinitionOrchestrator<T> : NodeSpecificOrchestrator<T, T> where T : SyntaxNode
{
    protected override MutationContext PrepareContext(T node, MutationContext context) => base.PrepareContext(node, context.Enter(MutationControl.Member));

    protected override void RestoreContext(MutationContext context) => base.RestoreContext(context.Leave());
}
