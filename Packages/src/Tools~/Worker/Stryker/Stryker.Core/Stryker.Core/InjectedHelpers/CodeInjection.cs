// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/InjectedHelpers/CodeInjection.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stryker.Core.InjectedHelpers;

public class CodeInjection
{
    private const string MutantContextClassName = "MutantContext";
    private const string StrykerNamespace = "Stryker";
    private const string Selector = "Stryker.MutantControl.IsActive(ID)";

    public CodeInjection()
    {
        HelperNamespace = GetRandomNamespace();
        SelectorExpression = Selector.Replace(StrykerNamespace, HelperNamespace);
    }

    public string SelectorExpression { get; init; }

    public string HelperNamespace { get; init; }

    private static string GetRandomNamespace()
    {
        // Create a string of characters and numbers allowed in the namespace
        const string ValidChars = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        var random = new Random();

        var chars = new char[15];
        for (var i = 0; i < 15; i++)
        {
            chars[i] = ValidChars[random.Next(0, ValidChars.Length)];
        }
        return StrykerNamespace + new string(chars);
    }

    /// <summary>
    /// Get a SyntaxNode describing the creation of static tracking object
    /// </summary>
    /// <returns>Returns new Stryker.MutantContext() with proper namespace</returns>
    public ObjectCreationExpressionSyntax GetContextClassConstructor() =>
        SyntaxFactory.ObjectCreationExpression(
            SyntaxFactory.QualifiedName(
                SyntaxFactory.IdentifierName(HelperNamespace),
                SyntaxFactory.IdentifierName(MutantContextClassName))
                .WithLeadingTrivia(SyntaxFactory.Space),
            SyntaxFactory.ArgumentList(),
            null);


    /// <summary>
    /// Get a SyntaxNode describing accessing a member of the mutant context class.
    /// </summary>
    /// <param name="member">Desired member</param>
    /// <returns>Returns Stryker.MutantContext.<paramref name="member"/> with proper namespace </returns>
    public MemberAccessExpressionSyntax GetContextClassAccessExpression(string member) =>
        SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(HelperNamespace),
                SyntaxFactory.IdentifierName(MutantContextClassName)),
            SyntaxFactory.IdentifierName(member));


    /// <summary>
    /// Checks if an expression is describing accessing a member of the mutant context class.
    /// </summary>
    /// <param name="memberAccess">expression to analyze</param>
    /// <param name="member">expected member name</param>
    /// <returns>Returns true if the expression is Stryker.MutantContext.<paramref name="member"/> with proper namespace </returns>
    public static bool IsContextAccessExpression(ExpressionSyntax memberAccess, string member) =>
        memberAccess is MemberAccessExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax
            {
                Name: IdentifierNameSyntax { Identifier.ValueText: MutantContextClassName }
            },
            Name.Identifier.ValueText: { } specificMember
        } && specificMember == member;
}
