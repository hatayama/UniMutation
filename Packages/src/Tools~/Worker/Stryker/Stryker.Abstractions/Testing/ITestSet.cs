// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/ITestSet.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Abstractions.Testing;

public interface ITestSet
{
    int Count { get; }
    ITestDescription this[string id] { get; }
    void RegisterTests(IEnumerable<ITestDescription> tests);
    void RegisterTest(ITestDescription test);
    IEnumerable<ITestDescription> Extract(IEnumerable<string> ids);
}
