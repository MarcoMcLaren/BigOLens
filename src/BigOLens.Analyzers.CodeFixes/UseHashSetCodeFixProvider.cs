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
/// Fix for BOL002: when a local List&lt;T&gt; is only ever constructed, Add-ed to,
/// and Contains-checked, swap it to a HashSet&lt;T&gt; so Contains becomes O(1).
/// Offered only when that usage profile holds — any other use of the list
/// (indexing, ordering, IndexOf, passing it on) suppresses the fix.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseHashSetCodeFixProvider))]
[Shared]
public sealed class UseHashSetCodeFixProvider : CodeFixProvider
{
    private const string Title = "Use HashSet<T> for O(1) lookups";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(DiagnosticIds.LinearLookupInLoop);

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
        var memberAccess = root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<MemberAccessExpressionSyntax>();
        if (memberAccess is null || memberAccess.Name.Identifier.ValueText != "Contains")
        {
            return;
        }

        if (memberAccess.Expression is not IdentifierNameSyntax receiverIdentifier)
        {
            return;
        }

        if (semanticModel.GetSymbolInfo(receiverIdentifier, context.CancellationToken).Symbol is not ILocalSymbol local)
        {
            return;
        }

        var declarator = local.DeclaringSyntaxReferences
            .Select(r => r.GetSyntax(context.CancellationToken))
            .OfType<VariableDeclaratorSyntax>()
            .FirstOrDefault();
        if (declarator?.Parent is not VariableDeclarationSyntax declaration ||
            declaration.Variables.Count != 1 ||
            declarator.Initializer?.Value is not BaseObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var member = declarator.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        if (member is null ||
            !AllUsagesAreAddOrContains(member, local, semanticModel, context.CancellationToken))
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                ct => ApplyFixAsync(context.Document, declaration, creation, ct),
                equivalenceKey: Title),
            diagnostic);
    }

    private static bool AllUsagesAreAddOrContains(
        MemberDeclarationSyntax member,
        ILocalSymbol local,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in member.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Identifier.ValueText != local.Name ||
                !SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, local))
            {
                continue;
            }

            var isAddOrContains =
                identifier.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } access &&
                access.Expression == identifier &&
                access.Name.Identifier.ValueText is "Add" or "Contains";
            if (!isAddOrContains)
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        VariableDeclarationSyntax declaration,
        BaseObjectCreationExpressionSyntax creation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacements = new System.Collections.Generic.Dictionary<SyntaxNode, SyntaxNode>();

        if (declaration.Type is GenericNameSyntax declaredType && declaredType.Identifier.ValueText == "List")
        {
            replacements[declaredType] = ToHashSetName(declaredType);
        }

        if (creation is ObjectCreationExpressionSyntax { Type: GenericNameSyntax createdType } &&
            createdType.Identifier.ValueText == "List")
        {
            replacements[createdType] = ToHashSetName(createdType);
        }

        if (replacements.Count == 0)
        {
            return document;
        }

        return document.WithSyntaxRoot(root.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]));
    }

    private static GenericNameSyntax ToHashSetName(GenericNameSyntax listName) =>
        listName.WithIdentifier(SyntaxFactory.Identifier("HashSet")).WithTriviaFrom(listName);
}
