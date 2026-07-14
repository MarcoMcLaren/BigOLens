using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BigOLens.Analyzers;

/// <summary>
/// BOL003: 's += x' (or 's = s + x') on a string inside a loop. Strings are
/// immutable, so every iteration copies the entire accumulated string — total
/// work grows quadratically with the final length.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StringConcatenationInLoopAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        DiagnosticIds.StringConcatenationInLoop,
        title: "String concatenation inside a loop",
        messageFormat:
            "Concatenating to '{0}' with '+' inside a loop copies the entire accumulated string on every iteration " +
            "(strings are immutable), so building a string of length n costs O(n²). Use a StringBuilder instead.",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description:
            "Each '+' on strings allocates a new string and copies both operands. Repeated in a loop this is " +
            "quadratic in the final string length. StringBuilder appends in amortized O(1).",
        helpLinkUri: "https://github.com/bigolens/BigOLens/blob/main/docs/RULES.md#bol003");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeAssignment, SyntaxKind.AddAssignmentExpression, SyntaxKind.SimpleAssignmentExpression);
    }

    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext context)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        if (assignment.Left is not IdentifierNameSyntax identifier)
        {
            return;
        }

        if (!LoopHelpers.IsInsideLoop(assignment))
        {
            return;
        }

        var leftType = context.SemanticModel.GetTypeInfo(assignment.Left, context.CancellationToken).Type;
        if (leftType?.SpecialType != SpecialType.System_String)
        {
            return;
        }

        if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
            !IsSelfConcatenation(assignment, identifier, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.GetLocation(), identifier.Identifier.ValueText));
    }

    /// <summary>True for 's = s + x' / 's = x + s' style assignments (any nesting of +).</summary>
    private static bool IsSelfConcatenation(
        AssignmentExpressionSyntax assignment,
        IdentifierNameSyntax target,
        SyntaxNodeAnalysisContext context)
    {
        if (assignment.Right is not BinaryExpressionSyntax right || !right.IsKind(SyntaxKind.AddExpression))
        {
            return false;
        }

        var targetSymbol = context.SemanticModel.GetSymbolInfo(target, context.CancellationToken).Symbol;
        if (targetSymbol is null)
        {
            return false;
        }

        return right
            .DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Any(id => id.Identifier.ValueText == target.Identifier.ValueText &&
                       SymbolEqualityComparer.Default.Equals(
                           context.SemanticModel.GetSymbolInfo(id, context.CancellationToken).Symbol,
                           targetSymbol));
    }
}
