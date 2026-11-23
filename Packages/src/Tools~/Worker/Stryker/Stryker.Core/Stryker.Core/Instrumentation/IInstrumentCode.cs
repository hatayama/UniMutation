// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Instrumentation/IInstrumentCode.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using System;

namespace Stryker.Core.Instrumentation;

/// <summary>
/// Implements code instrumentation logic.
/// Note that instrumentation methods have specific signature and are not part of the interface.
/// </summary>
public interface IInstrumentCode
{
    /// <summary>
    /// Returns the specific identifier, used for roll back
    /// </summary>
    string InstrumentEngineId { get; }

    /// <summary>
    /// Removes instrumentation.
    /// </summary>
    /// <param name="node">Node to be cleared.</param>
    /// <returns>returns a node without the instrumentation.</returns>
    /// <exception cref="InvalidOperationException">if the node was not instrumented (by this instrumentingEngine)</exception>
    SyntaxNode RemoveInstrumentation(SyntaxNode node);

    /// <summary>
    /// Checks if the instrumentation erases information, such as an assignment.
    /// </summary>
    /// <param name="node">node to analyze</param>
    /// <param name="predicate">predicate</param>
    /// <returns>true if the predicate is true on the default branch and false on at least another branch</returns>
    bool Erases(SyntaxNode node, Func<SyntaxNode, bool> predicate);
}
