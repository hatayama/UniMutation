// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Options/IThresholds.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions.Options;

public interface IThresholds
{
    int Break { get; init; }
    int High { get; init; }
    int Low { get; init; }
}
