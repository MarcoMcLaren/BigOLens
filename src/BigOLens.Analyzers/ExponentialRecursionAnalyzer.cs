using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BigOLens.Analyzers;

/// <summary>
/// BOL004: a method that calls itself two or more times on the same execution path
/// with no visible memoization — the naive-Fibonacci pattern, where each call fans
/// out into two more and runtime grows exponentially.
///
/// Conservative by design: self-calls in mutually exclusive branches (if/else,
/// ?:, switch arms) do not count as a pair, so binary search and similar
/// single-path recursion are never flagged, and any sign of memoization
/// (TryGetValue/ContainsKey/TryAdd/GetOrAdd) suppresses the rule.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExponentialRecursionAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticIds.ExponentialRecursion,
        title: "Multiple recursion without memoization",
        messageFormat:
            "'{0}' calls itself {1} times per invocation with no visible memoization. Each call fans out into more " +
            "calls, so the call tree — and the runtime — grows exponentially (likely O(2ⁿ)). " +
            "Cache results by input (memoization) or rewrite iteratively.",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description:
            "Recursion that branches into two or more self-calls per invocation (like naive Fibonacci) revisits the " +
            "same subproblems exponentially many times. Memoization or an iterative rewrite makes it linear.",
        helpLinkUri: "https://github.com/bigolens/BigOLens/blob/main/docs/RULES.md#bol004");

    private static readonly ImmutableHashSet<string> MemoizationMethodNames =
        ImmutableHashSet.Create("TryGetValue", "ContainsKey", "TryAdd", "GetOrAdd");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration, SyntaxKind.LocalFunctionStatement);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var (body, identifier) = context.Node switch
        {
            MethodDeclarationSyntax method => ((SyntaxNode?)(method.Body ?? (SyntaxNode?)method.ExpressionBody), method.Identifier),
            LocalFunctionStatementSyntax local => (local.Body ?? (SyntaxNode?)local.ExpressionBody, local.Identifier),
            _ => (null, default),
        };
        if (body is null)
        {
            return;
        }

        var methodSymbol = context.SemanticModel.GetDeclaredSymbol(context.Node, context.CancellationToken) as IMethodSymbol;
        if (methodSymbol is null)
        {
            return;
        }

        var selfCalls = new List<InvocationExpressionSyntax>();
        var sawMemoization = false;
        foreach (var invocation in body
            .DescendantNodes(n => n == body || !LoopHelpers.IsExecutionBoundary(n))
            .OfType<InvocationExpressionSyntax>())
        {
            var name = invocation.Expression switch
            {
                IdentifierNameSyntax id => id.Identifier.ValueText,
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                _ => null,
            };
            if (name is null)
            {
                continue;
            }

            if (MemoizationMethodNames.Contains(name))
            {
                sawMemoization = true;
                break;
            }

            if (name == identifier.ValueText &&
                context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol target &&
                SymbolEqualityComparer.Default.Equals(target.OriginalDefinition, methodSymbol.OriginalDefinition))
            {
                selfCalls.Add(invocation);
            }
        }

        if (sawMemoization || selfCalls.Count < 2)
        {
            return;
        }

        // Require at least one PAIR of self-calls that can run in the same invocation.
        var hasSamePathPair = false;
        for (var i = 0; i < selfCalls.Count && !hasSamePathPair; i++)
        {
            for (var j = i + 1; j < selfCalls.Count && !hasSamePathPair; j++)
            {
                hasSamePathPair = !AreMutuallyExclusive(selfCalls[i], selfCalls[j]);
            }
        }

        if (hasSamePathPair)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), identifier.ValueText, selfCalls.Count));
        }
    }

    /// <summary>
    /// True when the two nodes sit in mutually exclusive branches (if/else, the two
    /// arms of a conditional expression, or different switch sections/arms), meaning
    /// a single invocation can never execute both.
    /// </summary>
    private static bool AreMutuallyExclusive(SyntaxNode first, SyntaxNode second)
    {
        // Chain of (ancestor, child-on-the-path) pairs from `first` up to the root.
        var firstPath = new Dictionary<SyntaxNode, SyntaxNode>();
        for (SyntaxNode child = first, parent = first.Parent!; parent is not null; child = parent, parent = parent.Parent!)
        {
            firstPath[parent] = child;
        }

        for (SyntaxNode child = second, parent = second.Parent!; parent is not null; child = parent, parent = parent.Parent!)
        {
            if (!firstPath.TryGetValue(parent, out var firstChild))
            {
                continue;
            }

            // `parent` is the lowest common ancestor; `firstChild`/`child` are the
            // branches each node descends through.
            return parent switch
            {
                IfStatementSyntax ifStatement =>
                    (Contains(ifStatement.Statement, firstChild) && Contains(ifStatement.Else, child)) ||
                    (Contains(ifStatement.Else, firstChild) && Contains(ifStatement.Statement, child)),
                ConditionalExpressionSyntax conditional =>
                    (Contains(conditional.WhenTrue, firstChild) && Contains(conditional.WhenFalse, child)) ||
                    (Contains(conditional.WhenFalse, firstChild) && Contains(conditional.WhenTrue, child)),
                SwitchStatementSyntax => firstChild != child &&
                    firstChild is SwitchSectionSyntax && child is SwitchSectionSyntax,
                SwitchExpressionSyntax => firstChild != child &&
                    firstChild is SwitchExpressionArmSyntax && child is SwitchExpressionArmSyntax,
                _ => false,
            };
        }

        return false;
    }

    private static bool Contains(SyntaxNode? container, SyntaxNode node) =>
        container is not null && (container == node || container.Span.Contains(node.Span));
}
