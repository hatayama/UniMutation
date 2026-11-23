// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Utilities/Helpers/ITypeHandler.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Utilities.Helpers;

// describe a strategy that is specialized in a given type
// and support sub-specialization 
public interface ITypeHandler<in T>
{
    // supported type
    Type ManagedType { get; }
    // return true to confirm it can handle the give instance
    bool CanHandle(T t);
}
