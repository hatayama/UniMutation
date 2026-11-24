// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Configuration/IdProvider.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Threading;
using Stryker.Abstractions;

namespace Stryker.Configuration;

public class BasicIdProvider : IProvideId
{
    private int _id;

    public int NextId() => Interlocked.Increment(ref _id)-1;
}
