// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Reporting/IJsonMutant.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Abstractions.Reporting;

public interface IJsonMutant
{
    IEnumerable<string> CoveredBy { get; set; }
    string Description { get; init; }
    int? Duration { get; set; }
    string Id { get; init; }
    IEnumerable<string> KilledBy { get; set; }
    ILocation Location { get; init; }
    string MutatorName { get; init; }
    string Replacement { get; init; }
    bool? Static { get; init; }
    string Status { get; init; }
    string StatusReason { get; init; }
    int? TestsCompleted { get; set; }
}
