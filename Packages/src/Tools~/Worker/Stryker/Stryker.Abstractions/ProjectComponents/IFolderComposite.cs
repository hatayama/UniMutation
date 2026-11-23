// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ProjectComponents/IFolderComposite.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;

namespace Stryker.Abstractions.ProjectComponents;

public interface IFolderComposite : IProjectComponent
{
    IEnumerable<IReadOnlyProjectComponent> Children { get; }
    void Add(IProjectComponent child);
    void AddRange(IEnumerable<IProjectComponent> children);
}
