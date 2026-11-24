// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core.UnitTest/Mutators/PostfixUnaryMutatorTests.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Stryker.Core.Mutators;
using Stryker.Abstractions;

namespace Stryker.Core.UnitTest.Mutators;

[TestClass]
public class PostfixUnaryMutatorTests : TestBase
{
    [TestMethod]
    public void ShouldBeMutationLevelStandard()
    {
        var target = new PostfixUnaryMutator();
        target.MutationLevel.ShouldBe(MutationLevel.Standard);
    }

    [TestMethod]
    [DataRow(SyntaxKind.PostIncrementExpression, SyntaxKind.PostDecrementExpression)]
    [DataRow(SyntaxKind.PostDecrementExpression, SyntaxKind.PostIncrementExpression)]
    public void ShouldMutate(SyntaxKind original, SyntaxKind expected)
    {
        var target = new PostfixUnaryMutator();
        var originalNode = SyntaxFactory.PostfixUnaryExpression(original,
            SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(1)));

        var result = target.ApplyMutations(originalNode, null).ToList();

        var mutation = result.ShouldHaveSingleItem();
        mutation.ReplacementNode.IsKind(expected).ShouldBeTrue();
        mutation.Type.ShouldBe(Mutator.Update);
        mutation.DisplayName.ShouldBe($"{original} to {expected} mutation");
    }
}
