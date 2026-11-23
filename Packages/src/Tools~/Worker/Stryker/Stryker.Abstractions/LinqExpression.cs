// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/LinqExpression.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions;

/// <summary> Enumeration for the different kinds of linq expressions </summary>
public enum LinqExpression
{
    None,
    Distinct,
    Reverse,
    Average,
    AsEnumerable,
    OrderBy,
    OrderByDescending,
    FirstOrDefault,
    First,
    SingleOrDefault,
    Single,
    Last,
    All,
    Any,
    Skip,
    Take,
    SkipWhile,
    TakeWhile,
    Min,
    Max,
    Sum,
    Count,
    ThenBy,
    ThenByDescending,
    Union,
    Intersect,
    Concat,
    Except,
    IntersectBy,
    MaxBy,
    MinBy,
    Order,
    OrderDescending,
    SkipLast,
    TakeLast,
    UnionBy,
    Append,
    Prepend
}
