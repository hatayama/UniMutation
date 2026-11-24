// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Exceptions/CompilationException.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Exceptions;

/// <summary>
/// Represents errors which are related to roslyn compilation errors that we cannot fix,
/// but the user might also might not be able to fix
/// </summary>
public class CompilationException : Exception
{
    public CompilationException(string message) : base(message)
    {
    }
}
