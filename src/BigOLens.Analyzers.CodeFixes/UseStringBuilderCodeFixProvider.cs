using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BigOLens.Analyzers.CodeFixes;

/// <summary>
/// Fix for BOL003: rewrite a local string accumulator to a StringBuilder.
/// 'string s = init;' becomes 'var s = new StringBuilder(init);', each
/// 's += e' becomes 's.Append(e)', and every remaining read of 's' becomes
/// 's.ToString()'. Offered only for the simple local-accumulator pattern;
/// anything fancier (reassignment, ref/out, multi-variable declarations)
/// suppresses the fix rather than risking a wrong rewrite.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseStringBuilderCodeFixProvider))]
[Shared]
public sealed class UseStringBuilderCodeFixProvider : CodeFixProvider
{
    private const string Title = "Use StringBuilder to accumulate";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(DiagnosticIds.StringConcatenationInLoop);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || semanticModel is null)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        var assignment = root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<AssignmentExpressionSyntax>();
        if (assignment?.Left is not IdentifierNameSyntax leftIdentifier)
        {
            return;
        }

        if (semanticModel.GetSymbolInfo(leftIdentifier, context.CancellationToken).Symbol is not ILocalSymbol local)
        {
            return;
        }

        var declarator = local.DeclaringSyntaxReferences
            .Select(r => r.GetSyntax(context.CancellationToken))
            .OfType<VariableDeclaratorSyntax>()
            .FirstOrDefault();
        if (declarator?.Parent is not VariableDeclarationSyntax declaration ||
            declaration.Variables.Count != 1 ||
            declarator.Initializer is null)
        {
            return;
        }

        var member = declarator.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        if (member is null)
        {
            return;
        }

        var plan = BuildPlan(member, declarator, local, semanticModel, context.CancellationToken);
        if (plan is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                ct => ApplyFixAsync(context.Document, plan, ct),
                equivalenceKey: Title),
            diagnostic);
    }

    private sealed class RewritePlan
    {
        public RewritePlan(
            VariableDeclarationSyntax declaration,
            VariableDeclaratorSyntax declarator,
            List<AssignmentExpressionSyntax> appends,
            List<IdentifierNameSyntax> reads,
            string variableName)
        {
            Declaration = declaration;
            Declarator = declarator;
            Appends = appends;
            Reads = reads;
            VariableName = variableName;
        }

        public VariableDeclarationSyntax Declaration { get; }
        public VariableDeclaratorSyntax Declarator { get; }
        public List<AssignmentExpressionSyntax> Appends { get; }
        public List<IdentifierNameSyntax> Reads { get; }
        public string VariableName { get; }
    }

    /// <summary>
    /// Classifies every reference to the accumulator. Returns null (no fix) when any
    /// reference falls outside the safe pattern.
    /// </summary>
    private static RewritePlan? BuildPlan(
        MemberDeclarationSyntax member,
        VariableDeclaratorSyntax declarator,
        ILocalSymbol local,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var appends = new List<AssignmentExpressionSyntax>();
        var reads = new List<IdentifierNameSyntax>();
        var consumedIdentifiers = new HashSet<IdentifierNameSyntax>();

        foreach (var identifier in member.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Identifier.ValueText != local.Name ||
                !SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, local))
            {
                continue;
            }

            if (consumedIdentifiers.Contains(identifier))
            {
                continue;
            }

            switch (identifier.Parent)
            {
                // s += e  (must be a standalone statement so the rewrite to a call is legal)
                case AssignmentExpressionSyntax append when
                    append.Left == identifier &&
                    append.IsKind(SyntaxKind.AddAssignmentExpression) &&
                    append.Parent is ExpressionStatementSyntax:
                    appends.Add(append);
                    break;

                // s = s + e  (self must be the leftmost operand of a top-level +)
                case AssignmentExpressionSyntax selfAssign when
                    selfAssign.Left == identifier &&
                    selfAssign.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                    selfAssign.Parent is ExpressionStatementSyntax &&
                    LeftmostOperand(selfAssign.Right) is IdentifierNameSyntax leadingSelf &&
                    leadingSelf.Identifier.ValueText == local.Name:
                    appends.Add(selfAssign);
                    consumedIdentifiers.Add(leadingSelf);
                    break;

                // Any other write (s = ..., ref/out, s++) is outside the safe pattern.
                case AssignmentExpressionSyntax:
                case ArgumentSyntax { RefKindKeyword.RawKind: not (int)SyntaxKind.None }:
                case PostfixUnaryExpressionSyntax:
                case PrefixUnaryExpressionSyntax:
                    return null;

                default:
                    reads.Add(identifier);
                    break;
            }
        }

        if (appends.Count == 0)
        {
            return null;
        }

        return new RewritePlan(
            (VariableDeclarationSyntax)declarator.Parent!,
            declarator,
            appends,
            reads,
            local.Name);
    }

    private static ExpressionSyntax LeftmostOperand(ExpressionSyntax expression)
    {
        while (expression is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression))
        {
            expression = binary.Left;
        }

        return expression;
    }

    private static async Task<Document> ApplyFixAsync(Document document, RewritePlan plan, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacements = new Dictionary<SyntaxNode, SyntaxNode>
        {
            [plan.Declaration] = BuildBuilderDeclaration(plan),
        };

        foreach (var append in plan.Appends)
        {
            replacements[append] = BuildAppendCall(plan.VariableName, append).WithTriviaFrom(append);
        }

        foreach (var read in plan.Reads)
        {
            replacements[read] = SyntaxFactory.InvocationExpression(
                    SyntaxFactory.MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        read.WithoutTrivia(),
                        SyntaxFactory.IdentifierName("ToString")))
                .WithTriviaFrom(read);
        }

        var newRoot = root.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]);
        newRoot = EnsureSystemTextUsing(newRoot);
        return document.WithSyntaxRoot(newRoot);
    }

    private static VariableDeclarationSyntax BuildBuilderDeclaration(RewritePlan plan)
    {
        var initializer = plan.Declarator.Initializer!.Value;
        var isEmptyInitializer =
            initializer is LiteralExpressionSyntax { Token.ValueText: "" } ||
            initializer.ToString() == "string.Empty";

        var arguments = isEmptyInitializer
            ? SyntaxFactory.ArgumentList()
            : SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(initializer.WithoutTrivia())));

        var creation = SyntaxFactory.ObjectCreationExpression(SyntaxFactory.IdentifierName("StringBuilder"))
            .WithArgumentList(arguments)
            .WithNewKeyword(SyntaxFactory.Token(SyntaxKind.NewKeyword).WithTrailingTrivia(SyntaxFactory.Space));

        return plan.Declaration
            .WithType(SyntaxFactory.IdentifierName("var").WithTriviaFrom(plan.Declaration.Type))
            .WithVariables(SyntaxFactory.SingletonSeparatedList(
                plan.Declarator.WithInitializer(
                    plan.Declarator.Initializer!.WithValue(creation))));
    }

    private static ExpressionSyntax BuildAppendCall(string variableName, AssignmentExpressionSyntax append)
    {
        // For 's += e' the appended value is the whole right side; for 's = s + e + f'
        // it is everything after the leading self reference, re-associated as written.
        var appended = append.IsKind(SyntaxKind.AddAssignmentExpression)
            ? append.Right
            : StripLeadingSelf(append.Right);

        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(variableName),
                SyntaxFactory.IdentifierName("Append")),
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(appended.WithoutTrivia()))));
    }

    /// <summary>Turns the right side of 's = s + a + b' into 'a + b'.</summary>
    private static ExpressionSyntax StripLeadingSelf(ExpressionSyntax right)
    {
        if (right is not BinaryExpressionSyntax binary || !binary.IsKind(SyntaxKind.AddExpression))
        {
            return right;
        }

        if (binary.Left is IdentifierNameSyntax)
        {
            return binary.Right;
        }

        return binary.WithLeft(StripLeadingSelf(binary.Left));
    }

    private static SyntaxNode EnsureSystemTextUsing(SyntaxNode root)
    {
        if (root is not CompilationUnitSyntax compilationUnit)
        {
            return root;
        }

        if (compilationUnit.Usings.Any(u => u.Name?.ToString() == "System.Text"))
        {
            return root;
        }

        // With existing usings, match their line ending; when this becomes the first
        // using, add a blank line to separate it from the declarations below.
        var trailingTrivia = compilationUnit.Usings.Count > 0
            ? compilationUnit.Usings[compilationUnit.Usings.Count - 1].GetTrailingTrivia()
            : SyntaxFactory.TriviaList(SyntaxFactory.LineFeed, SyntaxFactory.LineFeed);

        var systemTextUsing = SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("System.Text"))
            .NormalizeWhitespace()
            .WithTrailingTrivia(trailingTrivia);
        return compilationUnit.AddUsings(systemTextUsing);
    }
}
