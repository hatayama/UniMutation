// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core.UnitTest/Mutators/BooleanMutatorTests.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Stryker.Abstractions;
using Stryker.Core.Mutators;

namespace Stryker.Core.UnitTest.Mutators;

[TestClass]
public class BooleanMutatorTests : TestBase
{
    [TestMethod]
    public void ShouldBeMutationLevelStandard()
    {
        var target = new BooleanMutator();
        target.MutationLevel.ShouldBe(MutationLevel.Standard);
    }

    [TestMethod]
    [DataRow(SyntaxKind.TrueLiteralExpression, SyntaxKind.FalseLiteralExpression)]
    [DataRow(SyntaxKind.FalseLiteralExpression, SyntaxKind.TrueLiteralExpression)]
    public void ShouldMutate(SyntaxKind original, SyntaxKind expected)
    {
        var target = new BooleanMutator();

        var result = target.ApplyMutations(SyntaxFactory.LiteralExpression(original), null).ToList();

        var mutation = result.ShouldHaveSingleItem();

        mutation.ReplacementNode.IsKind(expected).ShouldBeTrue();
        mutation.DisplayName.ShouldBe("Boolean mutation");
    }

    [TestMethod]
    [DataRow(SyntaxKind.NumericLiteralExpression)]
    [DataRow(SyntaxKind.StringLiteralExpression)]
    [DataRow(SyntaxKind.CharacterLiteralExpression)]
    [DataRow(SyntaxKind.NullLiteralExpression)]
    [DataRow(SyntaxKind.DefaultLiteralExpression)]
    public void ShouldNotMutate(SyntaxKind original)
    {
        var target = new BooleanMutator();

        var result = target.ApplyMutations(SyntaxFactory.LiteralExpression(original), null).ToList();

        result.ShouldBeEmpty();
    }
}
