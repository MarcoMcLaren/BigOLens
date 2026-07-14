using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BigOLens.Analyzers;

/// <summary>
/// BOL002: an O(n) method (Contains, IndexOf, Remove, Any(pred), First(pred),
/// Where(pred).First()) called on a List&lt;T&gt; or array inside a loop — each
/// iteration re-scans the collection, so total work is O(n²). HashSet&lt;T&gt; and
/// Dictionary&lt;K,V&gt; receivers are deliberately never flagged: their lookups are O(1).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LinearLookupInLoopAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticIds.LinearLookupInLoop,
        title: "O(n) collection lookup inside a loop",
        messageFormat:
            "'{0}.{1}()' scans the whole {2} front to back (O(n)); calling it inside this loop repeats that scan " +
            "every iteration, so total work grows with the square of the collection size (likely O(n²)). " +
            "A HashSet<T> or Dictionary<TKey, TValue> answers the same question in O(1).",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description:
            "List<T> and arrays answer Contains/IndexOf/Remove and predicate-based LINQ queries by scanning linearly. " +
            "Inside a loop this multiplies into quadratic work. Hash-based collections are not flagged because these " +
            "operations are O(1) there.",
        helpLinkUri: "https://github.com/bigolens/BigOLens/blob/main/docs/RULES.md#bol002");

    /// <summary>Instance methods on List&lt;T&gt; that scan linearly.</summary>
    private static readonly ImmutableHashSet<string> ListScanMethods =
        ImmutableHashSet.Create("Contains", "IndexOf", "Remove");

    /// <summary>LINQ extension methods that scan linearly when given a predicate.</summary>
    private static readonly ImmutableHashSet<string> LinqScanMethods =
        ImmutableHashSet.Create("Contains", "Any", "First", "FirstOrDefault");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return;
        }

        var methodName = memberAccess.Name.Identifier.ValueText;
        if (!ListScanMethods.Contains(methodName) && !LinqScanMethods.Contains(methodName))
        {
            return;
        }

        if (!LoopHelpers.IsInsideLoop(invocation))
        {
            return;
        }

        // Unwrap Where(pred).First()/FirstOrDefault()/Any() chains to the underlying source.
        var receiver = memberAccess.Expression;
        var viaWhere = false;
        if (receiver is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax inner } &&
            inner.Name.Identifier.ValueText == "Where" &&
            methodName is "First" or "FirstOrDefault" or "Any" or "Count")
        {
            receiver = inner.Expression;
            viaWhere = true;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol methodSymbol)
        {
            return;
        }

        // Only methods actually defined on List<T> or the LINQ Enumerable extensions —
        // never user-defined methods that happen to share a name.
        var isListInstanceMethod =
            methodSymbol.ContainingType.OriginalDefinition.SpecialType == SpecialType.None &&
            methodSymbol.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.List<T>" &&
            ListScanMethods.Contains(methodName);

        var isLinqExtension =
            methodSymbol.ContainingType.ToDisplayString() == "System.Linq.Enumerable" &&
            LinqScanMethods.Contains(methodName);

        if (!isListInstanceMethod && !isLinqExtension)
        {
            return;
        }

        // LINQ First/FirstOrDefault/Any are only linear scans when they filter:
        // either a predicate argument or an unwrapped Where(...) upstream.
        if (isLinqExtension && methodName is "Any" or "First" or "FirstOrDefault" &&
            !viaWhere && invocation.ArgumentList.Arguments.Count == 0)
        {
            return;
        }

        var receiverType = context.SemanticModel.GetTypeInfo(receiver, context.CancellationToken).Type;
        if (receiverType is null || !IsListOrArray(receiverType))
        {
            return;
        }

        var receiverText = receiver.ToString();
        var typeDescription = receiverType.TypeKind == TypeKind.Array
            ? "array"
            : receiverType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            memberAccess.Name.GetLocation(),
            receiverText,
            methodName,
            typeDescription));
    }

    private static bool IsListOrArray(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Array ||
        type.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.List<T>";
}
