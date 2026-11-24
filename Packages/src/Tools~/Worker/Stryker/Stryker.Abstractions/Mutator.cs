// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Abstractions/Mutator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
namespace Stryker.Abstractions;

public enum Mutator
{
    [MutatorDescription("Statements")]
    Statement,
    [MutatorDescription("Arithmetic operators")]
    Arithmetic,
    [MutatorDescription("Block statements")]
    Block,
    [MutatorDescription("Equality operators")]
    Equality,
    [MutatorDescription("Boolean literals")]
    Boolean,
    [MutatorDescription("Logical operators")]
    Logical,
    [MutatorDescription("Assignment statements")]
    Assignment,
    [MutatorDescription("Unary operators")]
    Unary,
    [MutatorDescription("Update operators")]
    Update,
    [MutatorDescription("Checked statements")]
    Checked,
    [MutatorDescription("Linq methods")]
    Linq,
    [MutatorDescription("String literals")]
    String,
    [MutatorDescription("Bitwise operators")]
    Bitwise,
    [MutatorDescription("Array initializer")]
    Initializer,
    [MutatorDescription("Regular expressions")]
    Regex,
    [MutatorDescription("Null coalescing")]
    NullCoalescing,
    [MutatorDescription("Math methods")]
    Math,
    [MutatorDescription("String Method")]
    StringMethod,
    [MutatorDescription("Conditional operators")]
    Conditional,
    [MutatorDescription("Collection expressions")]
    CollectionExpression
}
