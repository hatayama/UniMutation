// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Compiling/CSharpRollbackProcessResult.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Stryker.Core.Compiling;

public record CSharpRollbackProcessResult(
    Compilation Compilation,
    IEnumerable<int> RollbackedIds);
