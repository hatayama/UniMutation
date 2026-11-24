// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core.UnitTest/Mutators/TestMutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Stryker.Abstractions;

namespace Stryker.Core.UnitTest.Mutators;

public enum TestMutator
{
    [MutatorDescription("Simple mutator")]
    Simple,
    [MutatorDescription("Two descriptions mutator")]
    [MutatorDescription("Multi-description mutator")]
    MultipleDescriptions
}
