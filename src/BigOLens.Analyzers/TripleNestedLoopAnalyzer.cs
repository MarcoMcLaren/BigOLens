using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BigOLens.Analyzers;

/// <summary>
/// BOL005: loops nested three or more levels deep — work grows with the cube of
/// the input, which is rarely intentional. Reported once, on the innermost loop.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TripleNestedLoopAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticIds.TripleNestedLoop,
        title: "Triple-nested loop",
        messageFormat:
            "This loop is nested {0} levels deep. If each level scales with the input, the work grows " +
            "with its cube (likely O(n³)) — 1,000 items already mean a billion iterations. " +
            "Consider precomputing lookups or restructuring the algorithm.",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Triple-nested loops are rarely intentional and scale cubically with input size.",
        helpLinkUri: "https://github.com/bigolens/BigOLens/blob/main/docs/RULES.md#bol005");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeLoop,
            SyntaxKind.ForEachStatement,
            SyntaxKind.ForStatement,
            SyntaxKind.WhileStatement,
            SyntaxKind.DoStatement);
    }

    private static void AnalyzeLoop(SyntaxNodeAnalysisContext context)
    {
        var loop = context.Node;

        // Report only on innermost loops so a deep nest yields one diagnostic, not one per level.
        var containsNestedLoop = loop
            .DescendantNodes(descendIntoChildren: n => n == loop || !LoopHelpers.IsExecutionBoundary(n))
            .Any(LoopHelpers.IsLoop);
        if (containsNestedLoop)
        {
            return;
        }

        var depth = 1 + LoopHelpers.EnclosingLoops(loop).Count();
        if (depth >= 3)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, loop.GetFirstToken().GetLocation(), depth));
        }
    }
}
