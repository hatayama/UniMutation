// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ProjectComponents/ITestFile.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Stryker.Abstractions.Testing;

namespace Stryker.Abstractions.ProjectComponents;

public interface ITestFile
{
    string FilePath { get; init; }
    string Source { get; init; }
    SyntaxTree SyntaxTree { get; init; }
    IList<ITestCase> Tests { get; }

    void AddTest(string id, string name, SyntaxNode node);
    bool Equals(object obj);
    bool Equals(ITestFile other);
    int GetHashCode();
}
