// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.TestRunner/Tests/TestSet.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using System.Linq;
using Stryker.Abstractions.Testing;

namespace Stryker.TestRunner.Tests;

public class TestSet : ITestSet
{
    private readonly IDictionary<string, ITestDescription> _tests = new Dictionary<string, ITestDescription>();
    public int Count => _tests.Count;
    public ITestDescription this[string id] => _tests[id];

    public void RegisterTests(IEnumerable<ITestDescription> tests)
    {
        foreach (var test in tests)
        {
            RegisterTest(test);
        }
    }

    public void RegisterTest(ITestDescription test) => _tests[test.Id] = test;

    public IEnumerable<ITestDescription> Extract(IEnumerable<string> ids) => ids?.Select(i => _tests[i]) ?? Enumerable.Empty<ITestDescription>();
}
