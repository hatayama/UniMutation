// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Testing/TestFrameworks.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Testing;

[Flags]
public enum TestFrameworks
{
    MsTest = 1,
    xUnit = 2,
    NUnit = 4
}
