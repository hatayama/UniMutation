// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/IMutant.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Stryker.Abstractions.Testing;

namespace Stryker.Abstractions;

public interface IMutant : IReadOnlyMutant
{
    new int Id { get; set; }
    new Mutation Mutation { get; set; }
    new MutantStatus ResultStatus { get; set; }
    new string ResultStatusReason { get; set; }
    new ITestIdentifierSet CoveringTests { get; set; }
    new ITestIdentifierSet KillingTests { get; set; }
    new ITestIdentifierSet AssessingTests { get; set; }
    new bool CountForStats { get; }
    new bool IsStaticValue { get; set; }

    string DisplayName { get; }
    bool MustBeTestedInIsolation { get; set; }

    void AnalyzeTestRun(ITestIdentifiers failedTests, ITestIdentifiers resultRanTests, ITestIdentifiers timedOutTests, bool sessionTimedOut, bool sessionRuntimeError);
}
