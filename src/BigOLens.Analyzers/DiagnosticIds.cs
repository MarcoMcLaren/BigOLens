namespace BigOLens.Analyzers;

/// <summary>
/// Diagnostic IDs for all BigOLens rules. This file is source-linked into the
/// code-fix assembly, so both assemblies share these constants without a
/// project reference.
/// </summary>
public static class DiagnosticIds
{
    /// <summary>Nested loop over the same collection — likely O(n²).</summary>
    public const string NestedLoopSameCollection = "BOL001";

    /// <summary>O(n) collection method called inside a loop — likely O(n²).</summary>
    public const string LinearLookupInLoop = "BOL002";

    /// <summary>String concatenation with '+' inside a loop — O(n²) copying.</summary>
    public const string StringConcatenationInLoop = "BOL003";

    /// <summary>Recursion with multiple self-calls and no memoization — likely O(2ⁿ).</summary>
    public const string ExponentialRecursion = "BOL004";

    /// <summary>Triple-nested loops — likely O(n³).</summary>
    public const string TripleNestedLoop = "BOL005";

    /// <summary>Redundant LINQ re-iteration inside a loop. Reserved: rule ships in a future version.</summary>
    public const string RedundantLinqReiteration = "BOL006";
}
