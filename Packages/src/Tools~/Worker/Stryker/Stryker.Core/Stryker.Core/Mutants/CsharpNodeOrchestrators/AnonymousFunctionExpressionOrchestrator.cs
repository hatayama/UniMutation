// Derived from Stryker.NET (https://github.com/stryker-mutator/stryker-net), commit 8072f0c, src/Stryker.Core/Stryker.Core/Mutants/CsharpNodeOrchestrators/AnonymousFunctionExpressionOrchestrator.cs.
// Licensed under the Apache License, Version 2.0. Modified for UniMutation; see Packages/src/Tools~/Worker/Stryker/PORTING.md.
using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stryker.Core.Helpers;

namespace Stryker.Core.Mutants.CsharpNodeOrchestrators;

internal class AnonymousFunctionExpressionOrchestrator : BaseFunctionOrchestrator<AnonymousFunctionExpressionSyntax>
{
    protected override (BlockSyntax block, ExpressionSyntax expression) GetBodies(AnonymousFunctionExpressionSyntax node) => (node.Block, node.ExpressionBody);

    protected override ParameterListSyntax ParameterList(AnonymousFunctionExpressionSyntax node) => node switch {ParenthesizedLambdaExpressionSyntax parenthesizedLambda => parenthesizedLambda.ParameterList,
        SimpleLambdaExpressionSyntax simpleLambda => SyntaxFactory.ParameterList(SyntaxFactory.SingletonSeparatedList(simpleLambda.Parameter)),
        AnonymousMethodExpressionSyntax anonymousMethod => anonymousMethod.ParameterList,
        _ => throw new ArgumentOutOfRangeException(nameof(node), node, null)
    };

    protected override TypeSyntax ReturnType(AnonymousFunctionExpressionSyntax node) => null;

    // only the type that a lambda is converted to tells whether it returns a value; a body in braces with a return does not
    // compile where nothing is returned
    protected override TypeSyntax InferReturnType(AnonymousFunctionExpressionSyntax node, SemanticModel semanticModel) =>
        semanticModel?.GetSymbolInfo(node).Symbol is IMethodSymbol function && !ReturnsAValue(function)
            ? RoslynHelper.VoidTypeSyntax()
            : ReturnType(node);

    // an async lambda returns a value only when its task type has a type argument for it
    private static bool ReturnsAValue(IMethodSymbol function) =>
        !function.ReturnsVoid && (!function.IsAsync || function.ReturnType is INamedTypeSymbol { Arity: > 0 });

    protected override AnonymousFunctionExpressionSyntax SwitchToThisBodies(AnonymousFunctionExpressionSyntax node, BlockSyntax blockBody,
        ExpressionSyntax expressionBody) =>
        node.WithBody(blockBody).WithExpressionBody(expressionBody);
}
