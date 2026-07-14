# Contributing to BigOLens

Thanks for helping! The most valuable contribution is a new detection rule — this guide walks
through exactly that. Bug fixes and docs follow the same workflow minus the rule-specific parts.

## Ground rules

- **False positives are worse than false negatives.** A rule that cries wolf gets disabled and
  takes the analyzer's credibility with it. Every rule must document what it deliberately does
  NOT flag, with tests proving it.
- Every diagnostic message must explain the *mechanism* ("Contains scans the whole list, so…"),
  not just the verdict ("this is O(n²)").
- All rules are `Info` or `Warning` severity, never `Error` — this is heuristic analysis.

## Dev setup

```bash
dotnet build BigOLens.sln
dotnet test  BigOLens.sln
```

.NET SDK 10.0+ required. The analyzer projects target `netstandard2.0` (Roslyn requirement);
everything else targets `net10.0`.

## Adding a new detection rule

1. **Claim an ID.** Add a constant to `src/BigOLens.Analyzers/DiagnosticIds.cs` (next free
   `BOL###`). This file is source-linked into the code-fix assembly — no project reference needed.

2. **Write the analyzer** in `src/BigOLens.Analyzers/YourRuleAnalyzer.cs`:
   - One class per rule: `[DiagnosticAnalyzer(LanguageNames.CSharp)] sealed class … : DiagnosticAnalyzer`.
   - Expose the descriptor as `public static readonly DiagnosticDescriptor Rule` (tests use it).
   - In `Initialize`: `ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None)` and
     `EnableConcurrentExecution()`, then register the narrowest syntax/operation action possible.
   - Reuse `LoopHelpers` for loop nesting and boundary rules — analysis must not cross
     lambda/local-function boundaries (deferred execution breaks "runs once per iteration"
     reasoning).
   - `helpLinkUri` points at the rule's `docs/RULES.md` anchor.

3. **Add tests first** in `tests/BigOLens.Analyzers.Tests/YourRuleAnalyzerTests.cs` using the
   `Verify<TAnalyzer>` helper and `{|BOL###:flagged code|}` markup. Cover, at minimum:
   - the canonical positive case;
   - each documented not-flagged case (different collections, O(1) receivers, outside loops,
     behind lambda boundaries — whatever applies);
   - one message-content test via `DiagnosticResult.WithArguments(...)`.

4. **Optional code fix** in `src/BigOLens.Analyzers.CodeFixes/`:
   - Only offer the fix when the rewrite is provably behavior-preserving; bail out (offer
     nothing) in any situation you can't verify. See `UseHashSetCodeFixProvider` for the pattern.
   - Test with `Verify<TAnalyzer, TCodeFix>.CodeFixAsync(source, fixedSource)`, including a
     "diagnostic fires but no fix is offered" case (`fixedSource == source`).

5. **Document it:**
   - Add a section to `docs/RULES.md` (what fires, why it matters, what's deliberately not
     flagged, the fix).
   - Add the rule to `src/BigOLens.Analyzers/AnalyzerReleases.Unshipped.md` (release tracking).
   - If it's a good showcase, add a demo method to `samples/SampleProject/AnalyzerShowcase.cs`.

6. `dotnet test BigOLens.sln` and open a PR. CI builds, tests, packs, and runs the analyzer
   against BigOLens's own code.

## Working on the empirical pipeline

- Curve fitting lives in `src/BigOLens.Core/CurveFitting/` — tests fit synthetic noisy data of
  known shape (`tests/BigOLens.Core.Tests/CurveFitterTests.cs`). New candidate curves need a
  `ComplexityClass` entry (keep the enum ordered best→worst; the CI gate compares by order),
  a basis function, parser spellings, and synthetic-data tests.
- The BenchmarkDotNet harness is `src/BigOLens.Core/Benchmarking/` — be careful: anything you
  add to the measured path must be O(1) and tiny, or it distorts small-n measurements.

## Versioning

Semantic versioning; the analyzer package (`AnalyzersVersion`) and the CLI/testing packages
(`ToolsVersion`) version independently in `Directory.Build.props` — they evolve at different rates.
