using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BigOLens.Analyzers;

internal static class LoopHelpers
{
    public static bool IsLoop(SyntaxNode node) =>
        node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax;

    /// <summary>
    /// Nodes that end the "same execution frequency" region: code inside a lambda or
    /// local function does not necessarily run once per enclosing-loop iteration
    /// (it may be deferred), so analysis never crosses these boundaries.
    /// </summary>
    public static bool IsExecutionBoundary(SyntaxNode node) =>
        node is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;

    /// <summary>Enclosing loop statements, innermost first, without crossing execution boundaries.</summary>
    public static IEnumerable<SyntaxNode> EnclosingLoops(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (IsExecutionBoundary(current))
            {
                yield break;
            }

            if (IsLoop(current))
            {
                yield return current;
            }
        }
    }

    public static bool IsInsideLoop(SyntaxNode node)
    {
        foreach (var _ in EnclosingLoops(node))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Resolves the collection a loop iterates, when that is knowable with high
    /// confidence: the source expression of a foreach, or the collection whose
    /// Count/Length bounds a for-loop condition. Only symbols with stable identity
    /// (locals, parameters, fields, properties) are returned.
    /// </summary>
    public static ISymbol? GetIteratedCollectionSymbol(SyntaxNode loop, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var expression = loop switch
        {
            ForEachStatementSyntax forEach => forEach.Expression,
            ForStatementSyntax forLoop => GetForLoopBoundCollection(forLoop),
            _ => null,
        };

        if (expression is null)
        {
            return null;
        }

        var symbol = semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol;
        return symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol ? symbol : null;
    }

    /// <summary>Extracts 'coll' from conditions like 'i &lt; coll.Count' or 'coll.Length &gt; i'.</summary>
    private static ExpressionSyntax? GetForLoopBoundCollection(ForStatementSyntax forLoop)
    {
        if (forLoop.Condition is not BinaryExpressionSyntax condition)
        {
            return null;
        }

        if (!condition.IsKind(SyntaxKind.LessThanExpression) &&
            !condition.IsKind(SyntaxKind.LessThanOrEqualExpression) &&
            !condition.IsKind(SyntaxKind.GreaterThanExpression) &&
            !condition.IsKind(SyntaxKind.GreaterThanOrEqualExpression))
        {
            return null;
        }

        return TryGetCountedCollection(condition.Left) ?? TryGetCountedCollection(condition.Right);
    }

    private static ExpressionSyntax? TryGetCountedCollection(ExpressionSyntax expression)
    {
        if (expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name.Identifier.ValueText is "Count" or "Length")
        {
            return memberAccess.Expression;
        }

        return null;
    }
}
