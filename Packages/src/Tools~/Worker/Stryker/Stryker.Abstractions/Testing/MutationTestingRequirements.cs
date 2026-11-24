// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/MutationTestingRequirements.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Testing;

[Flags]
public enum MutationTestingRequirements
{
    None = 0,
    // mutation is static or executed inside à static context
    Static = 1,
    // mutation is covered outside test (before or after)
    CoveredOutsideTest = 2,
    // mutation needs to be activated ASAP when tested
    NeedEarlyActivation = 4,
    // mutation needs to be run in 'all tests' mode
    AgainstAllTests = 8,
    // not covered
    NotCovered = 256
}
