; Unshipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BOL001 | Performance | Info | Nested loop over the same collection, likely O(n²)
BOL002 | Performance | Warning | O(n) collection lookup inside a loop, likely O(n²)
BOL003 | Performance | Warning | String concatenation inside a loop, likely O(n²)
BOL004 | Performance | Warning | Multiple recursion without memoization, likely O(2ⁿ)
BOL005 | Performance | Warning | Triple-nested loop, likely O(n³)
