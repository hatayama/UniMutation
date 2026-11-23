// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Reporting/ISourceFile.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Stryker.Abstractions.Reporting;

public interface ISourceFile
{
    string Language { get; init; }
    ISet<IJsonMutant> Mutants { get; init; }
    string Source { get; init; }
}
