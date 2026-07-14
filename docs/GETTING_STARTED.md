# Getting started with BigOLens

BigOLens has two independent halves. Use either or both.

## Prerequisites

- .NET SDK 8.0 or later to consume the analyzer (any project type/TFM the analyzer supports).
- .NET SDK 10.0 or later to run the `bigolens` CLI and reference `BigOLens.Testing`.

## Part 1 — In-editor complexity warnings

1. Add the analyzer to any project:

   ```bash
   dotnet add package BigOLens.Analyzers
   ```

2. Build, or just open the project in Visual Studio, Rider, or VS Code (with C# extension).
   All three consume Roslyn analyzers from NuGet identically — no extension or plugin needed.

3. Try it — paste this anywhere:

   ```csharp
   static bool HasDuplicates(int[] ids)
   {
       var seen = new List<int>();
       foreach (var id in ids)
       {
           if (seen.Contains(id)) return true;   // ← BOL002 warning appears here
           seen.Add(id);
       }
       return false;
   }
   ```

4. Hover the warning for the explanation, or press the lightbulb: the built-in code fix swaps
   the `List<int>` for a `HashSet<int>`.

Tune severities per rule in `.editorconfig` (`dotnet_diagnostic.BOL001.severity = warning`) or
suppress one spot with `#pragma warning disable BOL002`. Full rule reference: [RULES.md](RULES.md).

## Part 2 — Measuring real complexity

1. Install the CLI once, globally, and add the attributes package to the project that holds
   your benchmark methods:

   ```bash
   dotnet tool install -g bigolens
   dotnet add package BigOLens.Testing
   ```

2. Mark a method. If it takes parameters, add a generator that builds them for a given n
   (generation runs during setup and is **not** measured):

   ```csharp
   using BigOLens.Testing;

   public class MyBenchmarks
   {
       [ComplexityBenchmark(
           InputSizes = new[] { 1_000, 10_000, 100_000, 1_000_000 },
           Expected = "O(n)")]                    // optional: enables the CI gate
       public long SumAll(int[] values)
       {
           long sum = 0;
           foreach (var v in values) sum += v;
           return sum;
       }

       [ComplexityGenerator(nameof(SumAll))]
       public static object[] GenerateSumAll(int n)
           => new object[] { Enumerable.Range(0, n).ToArray() };
   }
   ```

3. Run:

   ```bash
   bigolens run --project MyProject.csproj
   ```

   or, if you've already built:

   ```bash
   bigolens run --assembly bin/Release/net10.0/MyProject.dll --output complexity.html
   ```

   Useful flags: `--filter 'Sum*'` to run a subset, `--verbose` for raw BenchmarkDotNet logs.

4. Read the output:
   - Console: best-fit time and space complexity per method with R², plus runner-up candidates.
   - HTML report: per-method charts (measured points + fitted curve, log-log axes) for time and
     memory, with the raw data table. Single file, no network needed — attach it to a PR.

### Choosing input sizes

- Use at least 3 (better 4–6) sizes spanning **several orders of magnitude** — curve shapes
  separate at scale, not between n=100 and n=200.
- Keep the largest size small enough that a single call stays under ~a second, or runs get slow.
- Suspected exponential methods must use tiny sizes (n < 30) or O(2ⁿ) won't be considered.

### The CI gate

Any method with `Expected = "..."` fails the run (exit code 2) when its measured *time*
complexity is worse than declared. Exit codes: `0` pass, `1` usage/run error, `2` regression.

### Current limitations (v1)

- `async` methods are skipped with an explanation — benchmark a synchronous wrapper.
- Methods with parameters need a `[ComplexityGenerator]`; instance benchmark classes need a
  public parameterless constructor.
- Measurements run in-process (BenchmarkDotNet `InProcessEmitToolchain`): fast and reliable for
  growth curves; absolute numbers can differ slightly from a fully isolated benchmark.
