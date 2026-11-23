// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core.UnitTest/Mutators/StringMutatorTests.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Stryker.Core.Mutators;
using Stryker.Abstractions;

namespace Stryker.Core.UnitTest.Mutators;

[TestClass]
public class StringMutatorTests : TestBase
{
    [TestMethod]
    public void ShouldBeMutationLevelStandard()
    {
        var target = new StringMutator();
        target.MutationLevel.ShouldBe(MutationLevel.Standard);
    }

    [TestMethod]
    [DataRow("", "Stryker was here!")]
    [DataRow("foo", "")]
    public void ShouldMutate(string original, string expected)
    {
        var node = SyntaxFactory.LiteralExpression(SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal(original));
        var mutator = new StringMutator();

        var result = mutator.ApplyMutations(node, null).ToList();

        var mutation = result.ShouldHaveSingleItem();

        mutation.ReplacementNode.ShouldBeOfType<LiteralExpressionSyntax>()
            .Token.Value.ShouldBe(expected);
        mutation.DisplayName.ShouldBe("String mutation");
    }

    [TestMethod]
    public void ShouldNotMutateOnRegexExpression()
    {
        var expressionSyntax = SyntaxFactory.ParseExpression("new Regex(\"myregex\")");
        var literalExpression = expressionSyntax.DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }

    [TestMethod]
    public void ShouldNotMutateOnFullyDefinedRegexExpression()
    {
        var expressionSyntax = SyntaxFactory.ParseExpression("new System.Text.RegularExpressions.Regex(\"myregex\")");
        var literalExpression = expressionSyntax.DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }

    [TestMethod]
    public void ShouldNotMutateOnRegularExpressionInClass()
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(@"using System.Text.RegularExpressions;
namespace Stryker.Core.UnitTest.Mutators
{
    public class Test {
        public Regex GetRegex(){
            return new Regex(""myregex"");
        }
    }
}
");
        var literalExpression = syntaxTree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }

    [TestMethod]
    public void ShouldNotMutateOnGuidExpression()
    {
        var expressionSyntax = SyntaxFactory.ParseExpression("new Guid(\"00000-0000\")");
        var literalExpression = expressionSyntax.DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }

    [TestMethod]
    public void ShouldNotMutateOnFullyDefinedGuidExpression()
    {
        var expressionSyntax = SyntaxFactory.ParseExpression("new System.Guid(\"00000-0000\")");
        var literalExpression = expressionSyntax.DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }

    [TestMethod]
    public void ShouldNotMutateOnGuidInClass()
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(@"using System;
namespace Stryker.Core.UnitTest.Mutators
{
    public class Test {
        public Guid GetGuid(){
            return new Guid(""00000-0000"");
        }
    }
}
");
        var literalExpression = syntaxTree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var mutator = new StringMutator();
        var result = mutator.ApplyMutations(literalExpression, null).ToList();

        result.ShouldBeEmpty();
    }
}
