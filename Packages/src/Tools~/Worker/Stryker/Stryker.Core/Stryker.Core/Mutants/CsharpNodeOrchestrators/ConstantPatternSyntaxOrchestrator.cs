// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/ConstantPatternSyntaxOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;
internal class ConstantPatternSyntaxOrchestrator: NodeSpecificOrchestrator<ConstantPatternSyntax, ConstantPatternSyntax>
{
    protected override MutationContext PrepareContext(ConstantPatternSyntax node, MutationContext context) => base.PrepareContext(node, context).BlockInjection();

    protected override void RestoreContext(MutationContext context) => base.RestoreContext(context.EnableInjection());
}
