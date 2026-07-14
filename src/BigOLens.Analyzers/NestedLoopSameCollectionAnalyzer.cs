using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BigOLens.Analyzers;

/// <summary>
/// BOL001: a loop iterates a collection while an enclosing loop iterates the same
/// collection — every element gets paired with every element, which is O(n²).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedLoopSameCollectionAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticIds.NestedLoopSameCollection,
        title: "Nested loop over the same collection",
        messageFormat:
            "This loop iterates '{0}' inside another loop that also iterates '{0}'. " +
            "Every element is paired with every element, so the work grows with the square of the collection's size (likely O(n²)).",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description:
            "Nested iteration over the same collection performs n×n element visits. " +
            "If the inner loop searches for a match, a HashSet or Dictionary lookup usually reduces this to O(n).",
        helpLinkUri: "https://github.com/bigolens/BigOLens/blob/main/docs/RULES.md#bol001");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeLoop, SyntaxKind.ForEachStatement, SyntaxKind.ForStatement);
    }

    private static void AnalyzeLoop(SyntaxNodeAnalysisContext context)
    {
        var loop = context.Node;
        var innerCollection = LoopHelpers.GetIteratedCollectionSymbol(loop, context.SemanticModel, context.CancellationToken);
        if (innerCollection is null)
        {
            return;
        }

        foreach (var outerLoop in LoopHelpers.EnclosingLoops(loop))
        {
            var outerCollection = LoopHelpers.GetIteratedCollectionSymbol(outerLoop, context.SemanticModel, context.CancellationToken);
            if (SymbolEqualityComparer.Default.Equals(innerCollection, outerCollection))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, GetHeaderLocation(loop), innerCollection.Name));
                return;
            }
        }
    }

    private static Location GetHeaderLocation(SyntaxNode loop) => loop switch
    {
        ForEachStatementSyntax forEach => forEach.Expression.GetLocation(),
        ForStatementSyntax forLoop when forLoop.Condition is not null => forLoop.Condition.GetLocation(),
        _ => loop.GetLocation(),
    };
}
