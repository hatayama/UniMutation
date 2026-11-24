// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Reporting/IJsonTest.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions.Reporting;

public interface IJsonTest
{
    string Id { get; }
    ILocation Location { get; set; }
    string Name { get; set; }

    bool Equals(IJsonTest other);
    bool Equals(object obj);
    int GetHashCode();
}
