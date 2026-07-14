<p align="center">
  <img src="icon.png" alt="BigOLens logo" width="180">
</p>

<h1 align="center">BigOLens</h1>

<p align="center"><strong>Test. Analyze. Scale.</strong></p>

**Automated Big O complexity analysis for .NET** — catch accidental O(n²) before your users do.

BigOLens attacks complexity bugs from two directions:

1. **Static analysis** — a Roslyn analyzer that flags likely complexity issues *while you type*,
   in Visual Studio, JetBrains Rider, and VS Code (one NuGet package, zero IDE plugins), and in
   every `dotnet build`.
2. **Empirical proof** — a CLI that *runs* your method at increasing input sizes, measures time
   and memory with BenchmarkDotNet, fits the results against known complexity curves
   (O(1) … O(2ⁿ)), and renders an HTML report with graphs.

```
warning BOL002: 'seen.Contains()' scans the whole List<int> front to back (O(n));
calling it inside this loop repeats that scan every iteration, so total work grows
with the square of the collection size (likely O(n²)). A HashSet<T> or
Dictionary<TKey, TValue> answers the same question in O(1).
```

```
Method           | Time  | R²     | Memory | R²     | Expected | Verdict
-----------------+-------+--------+--------+--------+----------+--------
BubbleSort       | O(n²) | 0.9999 | O(1)   | 1.0000 | O(n²)    | PASS
Deduplicate      | O(n²) | 0.9998 | O(n)   | 0.9967 | —        | —
DictionaryLookup | O(1)  | 0.9812 | O(1)   | 1.0000 | O(1)     | PASS
SumAll           | O(n)  | 0.9999 | O(1)   | 1.0000 | O(n)     | PASS
```

A full sample HTML report (self-contained, works offline) is checked in at
[docs/sample-report.html](docs/sample-report.html).

## Getting started in 2 minutes

### In-editor warnings (static analysis)

```bash
dotnet add package BigOLens.Analyzers
```

That's it. Warnings appear in VS/Rider/VS Code and in `dotnet build` output. Each rule explains
the *mechanism*, not just the verdict — see [docs/RULES.md](docs/RULES.md) for all rules
(BOL001–BOL005), suppression, and severity configuration.

### Empirical measurement (CLI)

```bash
dotnet tool install -g bigolens
dotnet add package BigOLens.Testing
```

Mark a method and tell BigOLens how to build its input for a given size n:

```csharp
using BigOLens.Testing;

public class MyBenchmarks
{
    [ComplexityBenchmark(InputSizes = new[] { 100, 1_000, 10_000, 100_000 }, Expected = "O(n)")]
    public bool ContainsCheck(List<int> data, int target) => data.Contains(target);

    [ComplexityGenerator(nameof(ContainsCheck))]
    public static object[] GenerateInput(int n)
    {
        var list = Enumerable.Range(0, n).ToList();
        return new object[] { list, n - 1 };   // worst case: match at the end
    }
}
```

Run it:

```bash
bigolens run --project MyProject.csproj
# or against an already-built assembly:
bigolens run --assembly bin/Release/net10.0/MyProject.dll --output report.html
```

You get a console summary and a single-file HTML report with measured points, the best-fit curve,
and R² scores for the top candidates — for time *and* memory, independently.

### CI gate against complexity regressions

If a method declares `Expected = "O(n)"` and measures worse, `bigolens run` exits with code 2 —
fail the pipeline, block the PR:

```yaml
- run: bigolens run --project src/MyProject/MyProject.csproj
```

## How the curve fitting works

For each method, BigOLens collects (n, mean time) and (n, allocated bytes) pairs, then fits each
candidate model `f(n) = c·g(n)` for g ∈ { 1, log n, n, n·log n, n², n³, 2ⁿ } by least-squares
(O(2ⁿ) only when all n < 30). Candidates are ranked by R², and the report shows the top three —
real measurements are noisy, and two curves can legitimately be close. Time and space are fitted
independently because they routinely differ.

## What BigOLens is not

- **Not a proof.** Static rules are conservative heuristics (false positives are treated as bugs);
  the empirical tool measures *your* inputs on *your* machine — it can't see a cliff beyond the
  largest n you test.
- **v1 analyzes C# only**, and benchmarking `async` methods is not supported yet (they're
  reported and skipped).

## Repository layout

| Project | What it is |
|---|---|
| `src/BigOLens.Analyzers` (+ `.CodeFixes`) | Roslyn analyzer + code fixes, ships as the `BigOLens.Analyzers` package |
| `src/BigOLens.Testing` | `[ComplexityBenchmark]` / `[ComplexityGenerator]` attributes |
| `src/BigOLens.Core` | Discovery, BenchmarkDotNet orchestration, curve fitting (MathNet.Numerics) |
| `src/BigOLens.Reporting` | Self-contained HTML report generation (embedded Chart.js) |
| `src/BigOLens.Cli` | The `bigolens` dotnet global tool |
| `samples/SampleProject` | O(1), O(n), O(n²), and hidden-O(n²) demos for both halves of the tool |

## Contributing

New detection rules are the most wanted contribution — see
[CONTRIBUTING.md](CONTRIBUTING.md) for a walkthrough of adding one. The analyzer package and the
CLI tool are versioned independently (`AnalyzersVersion` / `ToolsVersion` in
`Directory.Build.props`).

## License

MIT — see [LICENSE](LICENSE).
