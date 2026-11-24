// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/MutantInfo.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;

namespace Stryker.Core.Mutants;

/// <summary>
/// Used to keep track of mutant info. For example during the rollback process.
/// </summary>
public class MutantInfo
{
    public int? Id { get; set; }
    public string Engine { get; set; }
    public string Type { get; set; }
    public SyntaxNode Node { get; set; }
}
