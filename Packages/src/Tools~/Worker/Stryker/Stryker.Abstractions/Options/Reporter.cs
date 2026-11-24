// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Options/Reporter.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions.Options;

public enum Reporter
{
    All,
    Progress,
    Dots,
    ClearText,
    ClearTextTree,
    Json,
    Html,
    Dashboard,
    RealTimeDashboard,
    Markdown,
    Baseline,
    Gitlab
}
