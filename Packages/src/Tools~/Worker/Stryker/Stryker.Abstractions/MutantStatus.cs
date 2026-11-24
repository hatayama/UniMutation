// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/MutantStatus.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions;

public enum MutantStatus
{
    Pending,
    Killed,
    Survived,
    Timeout,
    CompileError,
    Ignored,
    NoCoverage,
    RuntimeError
}
