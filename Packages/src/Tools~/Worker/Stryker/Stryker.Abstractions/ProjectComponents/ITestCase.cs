// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ProjectComponents/ITestCase.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using Microsoft.CodeAnalysis;

namespace Stryker.Abstractions.ProjectComponents;

public interface ITestCase
{
    string Id { get; init; }
    string Name { get; init; }
    SyntaxNode Node { get; init; }

    bool Equals(object obj);
    bool Equals(ITestCase other);
    int GetHashCode();
}
