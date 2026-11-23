// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ProjectComponents/IFileLeaf.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;

namespace Stryker.Abstractions.ProjectComponents;

public interface IReadOnlyFileLeaf : IReadOnlyProjectComponent
{
    string SourceCode { get; }
}

public interface IFileLeaf : IReadOnlyFileLeaf
{
    new string SourceCode { get; set; }

    SyntaxTree SyntaxTree { get; set; }

    SyntaxTree MutatedSyntaxTree { get; set; }
}
