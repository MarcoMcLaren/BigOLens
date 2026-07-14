# BigOLens — Design Document

Date: 2026-07-13
Status: Approved (brief authored by user; clarifying questions answered in session)

## Vision

BigOLens is an open-source .NET tool for automated Big O complexity analysis of C# code, via:

1. **Static analysis** — a Roslyn analyzer NuGet package (`BigOLens.Analyzers`) that flags likely
   complexity issues in-editor and at build time in VS, Rider, and VS Code (all consume Roslyn
   analyzers identically; no per-IDE plugins).
2. **Empirical analysis** — a `dotnet` global tool (`bigolens`) that runs `[ComplexityBenchmark]`
   methods at increasing input sizes with BenchmarkDotNet, fits (n, time) and (n, bytes) data
   against candidate complexity curves, and emits a console summary + self-contained HTML report.

## Decisions resolved in session (deltas from the brief)

| Topic | Decision |
|---|---|
| Target framework | `net10.0` for CLI/Core/Testing/Reporting/tests/samples (no .NET 9 SDK on machine; 9 is STS). Analyzer stays `netstandard2.0` per Roslyn requirements. |
| Version control | **No git** in this session. CI workflow file still written for later use. |
| BenchmarkDotNet execution | **In-process** (`InProcessEmitToolchain`) — reliable when loading arbitrary user assemblies from a global tool; adequate rigor for growth-curve fitting. |
| Chart.js | **Embedded inline** in the HTML report (checked-in minified asset, embedded resource). Truly self-contained single file. |
| Code fixes | BOL002 (List→HashSet when only `.Contains` used), BOL003 (StringBuilder rewrite). BOL004 gets diagnostic + rich message but **no auto-fix** (generic memoization rewrite is not feasible to do correctly). |
| Rule scope v1 | BOL001–BOL005 implemented and tested. BOL006 (LINQ re-iteration) documented as planned — highest false-positive risk, brief requires first 4 only. |

## Part 1: Static analyzer (`BigOLens.Analyzers`)

netstandard2.0, `Microsoft.CodeAnalysis.CSharp` (pinned to a broadly-compatible 4.x),
packaged with assemblies under `analyzers/dotnet/cs`. Concurrent execution enabled,
generated code excluded. All diagnostics support `#pragma warning disable BOLxxx` and
`.editorconfig` severity overrides (standard Roslyn behavior — nothing extra to build).

| ID | Rule | Severity | Code fix |
|---|---|---|---|
| BOL001 | Nested loop over the same collection → likely O(n²). Conservative: inner and outer loop demonstrably iterate the same collection symbol (foreach over same identifier, or `for` bounded by same `.Count`/`.Length`). | Info | — |
| BOL002 | O(n) method (`Contains`, `IndexOf`, `Remove`, `Any(pred)`, `First(pred)`) on `List<T>`/array inside a loop → likely O(n²). Knows `HashSet<T>`/`Dictionary<K,V>`/`ISet<T>` are O(1) and never flags them. | Warning | Swap `List<T>` → `HashSet<T>` when the variable's only meaningful use is `.Contains` |
| BOL003 | String concatenation with `+`/`+=` on a variable inside a loop → O(n²) copying. | Warning | Rewrite to `StringBuilder` (simple local-variable pattern only) |
| BOL004 | Recursive method with ≥2 self-calls per invocation and no memoization evidence → likely O(2ⁿ). | Warning | — (message explains memoization / iterative rewrite) |
| BOL005 | Triple-nested loops → likely O(n³). | Warning | — |
| BOL006 | *(planned, not in v1)* Redundant LINQ re-iteration inside a loop. | Info | — |

Messages explain the mechanism (e.g. why `.Contains` in a loop is quadratic), not just the class.
Principle: **false positives are worse than false negatives** — every rule errs conservative.

## Part 2: Empirical pipeline

### `BigOLens.Testing` (netstandard2.0)
- `[ComplexityBenchmark(InputSizes = ..., Expected = "O(n)")]` on instance/static methods.
- `[ComplexityGenerator(nameof(Target))]` on a static `object[] Generate(int n)` method.
- Async methods (Task/ValueTask return) are reported unsupported and skipped (v1 non-goal).

### `BigOLens.Core` (net10.0)
- **Discovery**: reflection over an assembly path, custom `AssemblyLoadContext` probing the
  assembly's directory for dependencies.
- **Measurement**: one generic BenchmarkDotNet harness class; static registry carries the target
  delegate (compiled expression tree, not `DynamicInvoke`, so invocation overhead is ~constant and
  tiny); `[ParamsSource]` for input sizes; `[GlobalSetup]` invokes the generator (generation is NOT
  measured); `MemoryDiagnoser` for bytes/op; `InProcessEmitToolchain`; short-run job defaults.
- **Curve fitting**: candidates O(1), O(log n), O(n), O(n log n), O(n²), O(n³), O(2ⁿ) (2ⁿ only when
  max n < 30). Fit `f(n) = c·g(n)` by least squares via MathNet.Numerics; compute R²; rank; report
  top 3. Run independently for time and allocated bytes.
- **CI gate**: `Expected` parsed to an ordered `ComplexityClass`; exit code non-zero when any
  method's best-fit time complexity is strictly worse than expected.

### `BigOLens.Reporting` (net10.0)
- Single self-contained HTML file: embedded Chart.js (checked-in minified asset), per-method time
  chart + memory chart (measured points + best-fit curve overlay, log axes), raw data tables.

### `BigOLens.Cli` (net10.0, packs as global tool `bigolens`)
- `bigolens run --assembly <dll> | --project <csproj> [--output <html>] [--filter <glob>]`.
- `--project` shells out to `dotnet build` then locates the output assembly.
- Console summary table: method, best-fit time O + R², best-fit space O + R², expected/verdict.

## Repo structure, stack, docs, CI

Exactly as the brief specifies: `src/{Analyzers,Testing,Core,Cli,Reporting}`,
`tests/{Analyzers.Tests,Core.Tests,Cli.Tests}` (xunit), `samples/SampleProject` (O(1), O(n), O(n²),
hidden-O(n²) `.Contains`-in-a-loop; plus code that lights up each analyzer rule),
`docs/{README,GETTING_STARTED,RULES}.md`, `CONTRIBUTING.md`, MIT `LICENSE`,
`.github/workflows/ci.yml` (build → test → pack → analyzer dogfood on own codebase), sample HTML
report checked into `docs/`. Analyzer and CLI versioned independently
(`AnalyzersVersion` / `ToolsVersion` MSBuild properties).

## Testing strategy

- **Analyzers.Tests**: `Microsoft.CodeAnalysis.Testing` xunit verifiers; per rule: positive cases,
  the documented negative cases (HashSet, different collections, non-loop context), and code-fix
  before/after verification.
- **Core.Tests**: curve fitting against synthetic data of known shape (with noise) must pick the
  right class; `ComplexityClass` parsing/ordering; CI-gate verdict logic.
- **Cli.Tests**: discovery of attributed methods, async rejection, argument handling; end-to-end
  smoke against the sample assembly.
