// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Compiling/CompilingProcessResult.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Core.Compiling;

public record CompilingProcessResult(bool Success, IEnumerable<int> RolledbackIds);
