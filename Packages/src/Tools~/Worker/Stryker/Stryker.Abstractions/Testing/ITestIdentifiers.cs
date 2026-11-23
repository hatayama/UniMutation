// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/ITestIdentifiers.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Abstractions.Testing;


public interface ITestIdentifiers
{
    IEnumerable<string> GetIdentifiers();
    int Count { get; }
    bool IsEmpty { get; }
    bool IsEveryTest { get; }
    bool Contains(string testId);
}

public interface ITestIdentifierSet : ITestIdentifiers
{
    ITestIdentifierSet Merge(ITestIdentifiers other);
    ITestIdentifierSet Intersect(ITestIdentifiers other);
    ITestIdentifierSet Excluding(ITestIdentifiers testsToSkip);
    bool IsIncludedIn(ITestIdentifiers other);
    bool ContainsAny(ITestIdentifiers other);
}
