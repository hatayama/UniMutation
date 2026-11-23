// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/ITestGuids.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using System.Collections.Generic;

namespace Stryker.Abstractions.Testing;

// represents a simple list of test identifier with some properties
public interface ITestGuids
{
    public IEnumerable<Guid> GetGuids();
    int Count { get; }
    bool IsEmpty { get; }
    bool IsEveryTest { get; }
    ITestGuids Merge(ITestGuids other);
    bool Contains(Guid testId);
    bool ContainsAny(ITestGuids other);
    bool IsIncludedIn(ITestGuids other);
    ITestGuids Intersect(ITestGuids other);
}
