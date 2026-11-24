// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/ProjectComponents/IProjectComponent.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Collections.Generic;
using Stryker.Abstractions.Options;

namespace Stryker.Abstractions.ProjectComponents;

public interface IReadOnlyProjectComponent
{
    string FullPath { get; }
    IEnumerable<IMutant> Mutants { get; }
    IFolderComposite Parent { get; }
    string RelativePath { get; set; }
    Display DisplayFile { get; set; }
    Display DisplayFolder { get; set; }
    IEnumerable<IReadOnlyMutant> TotalMutants();
    IEnumerable<IReadOnlyMutant> ValidMutants();
    IEnumerable<IReadOnlyMutant> UndetectedMutants();
    IEnumerable<IReadOnlyMutant> DetectedMutants();
    IEnumerable<IReadOnlyMutant> InvalidMutants();
    IEnumerable<IReadOnlyMutant> IgnoredMutants();
    IEnumerable<IReadOnlyMutant> NotRunMutants();

    Health CheckHealth(IThresholds threshold);
    IEnumerable<IFileLeaf> GetAllFiles();
    void Display();
    double GetMutationScore();
}

public delegate void Display(IReadOnlyProjectComponent current);

public interface IProjectComponent : IReadOnlyProjectComponent
{
    new string FullPath { get; set; }
    new IEnumerable<IMutant> Mutants { get; set; }
    new IFolderComposite Parent { get; set; }
    new string RelativePath { get; set; }
}
