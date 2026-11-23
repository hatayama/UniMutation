// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Exceptions/NoTestProjectsException.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;

namespace Stryker.Abstractions.Exceptions;

/// <summary>
/// Represents error when no test projects are found in the solution or configured for stryker.
/// </summary>
public class NoTestProjectsException : Exception
{
    public NoTestProjectsException()
        : base("No test projects found. Please add a test project to your solution or fix your stryker config.")
    {
    }
}
