// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/INodeOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Stryker.Utilities.Helpers;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

internal interface INodeOrchestrator : ITypeHandler<SyntaxNode>
{
    SyntaxNode Mutate(SyntaxNode node, SemanticModel semanticModel, MutationContext context);
}
