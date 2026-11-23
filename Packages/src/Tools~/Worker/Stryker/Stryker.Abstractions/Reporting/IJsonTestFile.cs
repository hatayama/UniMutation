// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Reporting/IJsonTestFile.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Stryker.Abstractions.ProjectComponents;

namespace Stryker.Abstractions.Reporting;

public interface IJsonTestFile
{
    string Language { get; init; }
    string Source { get; init; }
    ISet<IJsonTest> Tests { get; set; }

    void AddTestFile(ITestFile testFile);
}
