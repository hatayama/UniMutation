// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/IFrameworkTestDescription.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Testing;

public interface IFrameworkTestDescription
{
    TestFrameworks Framework { get; }

    ITestDescription Description { get; }

    TimeSpan InitialRunTime { get; }

    string Id { get; }

    int NbSubCases { get; }

    ITestCase Case { get; }

    void RegisterInitialTestResult(ITestResult result);

    void AddSubCase();

    void ClearInitialResult();
}
