// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ITimeoutValueCalculator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions;

public interface ITimeoutValueCalculator
{
    int CalculateTimeoutValue(int estimatedTime);
    int DefaultTimeout { get; }
}
