// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Reporting/IJsonReport.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Abstractions.Reporting;

public interface IJsonReport
{
    IDictionary<string, ISourceFile> Files { get; init; }
    string ProjectRoot { get; init; }
    string SchemaVersion { get; init; }
    IDictionary<string, IJsonTestFile> TestFiles { get; set; }
    IDictionary<string, int> Thresholds { get; init; }
}
