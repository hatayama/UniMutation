// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Baseline/IBaselineProvider.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Threading.Tasks;
using Stryker.Abstractions.Reporting;

namespace Stryker.Abstractions.Baseline;

public interface IBaselineProvider
{
    Task<IJsonReport> Load(string version);
    Task Save(IJsonReport report, string version);
}
