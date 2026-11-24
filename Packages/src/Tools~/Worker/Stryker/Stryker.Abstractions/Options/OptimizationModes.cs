// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Options/OptimizationModes.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Options;

// Optimization options 
[Flags]
public enum OptimizationModes
{
    None = 0,
    SkipUncoveredMutants = 1,
    CoverageBasedTest = 2,
    DisableBail = 4,
    CaptureCoveragePerTest = 8,
    DisableMixMutants = 16,
}
