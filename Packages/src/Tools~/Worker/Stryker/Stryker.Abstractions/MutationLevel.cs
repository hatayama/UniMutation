// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/MutationLevel.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions;

public enum MutationLevel
{
    Basic = 0,
    Standard = 25,
    Advanced = 50,
    Complete = 100
}
