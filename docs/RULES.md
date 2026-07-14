# BigOLens diagnostic rules

All rules live in the `BigOLens.Analyzers` NuGet package and follow standard Roslyn analyzer
conventions:

- **Suppress one occurrence** with `#pragma warning disable BOL002` / `#pragma warning restore BOL002`.
- **Change a rule's severity** project-wide in `.editorconfig`:
  `dotnet_diagnostic.BOL001.severity = warning` (or `none`, `suggestion`, `error`).

Static complexity analysis is fundamentally heuristic. These rules are deliberately
conservative — a missed issue is annoying, a false alarm teaches people to ignore the analyzer.
When you need ground truth, measure with the `bigolens` CLI instead.

---

## BOL001 — Nested loop over the same collection

**Severity:** Info · **Likely complexity:** O(n²)

Fires when a `foreach`/`for` loop iterates a collection inside another loop that iterates the
*same* collection (same local, parameter, field, or property — including `for` loops bounded by
its `.Count`/`.Length`).

```csharp
foreach (var a in items)
{
    foreach (var b in items)   // BOL001: every element × every element
    {
        if (a + b == target) { ... }
    }
}
```

**Why it matters:** each element is paired with every element: n × n visits.

**Not flagged:** loops over different collections, sequential (non-nested) loops, loops inside
lambdas/local functions (they may run on a different schedule than the enclosing loop).

**Typical fix:** precompute a `HashSet<T>`/`Dictionary<TKey,TValue>` and probe it in a single pass.

---

## BOL002 — O(n) collection lookup inside a loop

**Severity:** Warning · **Likely complexity:** O(n²) · **Code fix:** swap `List<T>` → `HashSet<T>`

Fires when `Contains`, `IndexOf`, or `Remove` on a `List<T>`, or predicate-based LINQ
(`Any(x => …)`, `First(x => …)`, `Where(…).First()`, LINQ `Contains`) on a `List<T>` or array,
is called inside a loop.

```csharp
var seen = new List<int>();
foreach (var id in ids)
{
    if (seen.Contains(id))    // BOL002: linear scan, every iteration
        return true;
    seen.Add(id);
}
```

**Why it matters:** these methods scan the collection front to back. Inside a loop, that scan
repeats every iteration — quadratic total work that looks like a single innocent line.

**Not flagged (by design):** `HashSet<T>.Contains`, `Dictionary<K,V>.ContainsKey`/`TryGetValue`
(O(1) operations), parameterless `Any()` (O(1)), calls outside loops, calls inside deferred
lambdas, user-defined methods that merely share these names.

**Code fix:** when the receiver is a local `List<T>` used only for `Add` + `Contains`, the fix
rewrites the declaration to `HashSet<T>`. Any other usage (indexing, ordering) suppresses the fix.

---

## BOL003 — String concatenation with `+` inside a loop

**Severity:** Warning · **Likely complexity:** O(n²) · **Code fix:** rewrite to `StringBuilder`

Fires on `s += part` or `s = s + part` on a `string` inside a loop.

```csharp
var result = "";
foreach (var part in parts)
{
    result += part;    // BOL003: copies the whole accumulated string each time
}
```

**Why it matters:** strings are immutable — every `+` allocates a new string and copies both
operands. Building an n-character string this way costs O(n²) copying.

**Not flagged:** concatenation outside loops, numeric `+=`, plain reassignment (`s = part`).

**Code fix:** rewrites the simple local-accumulator pattern to
`var s = new StringBuilder(…)` / `s.Append(part)` / `s.ToString()`. Reassignment or `ref`/`out`
usage suppresses the fix.

---

## BOL004 — Multiple recursion without memoization

**Severity:** Warning · **Likely complexity:** O(2ⁿ)

Fires when a method (or local function) calls itself **two or more times on the same execution
path** with no visible memoization — the naive-Fibonacci pattern.

```csharp
long Fib(int n) => n <= 1 ? n : Fib(n - 1) + Fib(n - 2);   // BOL004
```

**Why it matters:** each invocation fans out into two more; the call tree doubles per level.
`Fib(50)` is ~2⁵⁰ calls.

**Not flagged (by design):** single recursion (factorial), self-calls in mutually exclusive
branches — `if`/`else`, the two arms of `?:`, different `switch` arms — (binary search recurses
twice *textually* but once *per call*), and methods showing memoization evidence
(`TryGetValue`, `ContainsKey`, `TryAdd`, `GetOrAdd`).

**Typical fix:** memoize results in a `Dictionary<TInput, TResult>`, or rewrite iteratively.
(No automatic code fix: a correct memoization rewrite depends on parameter shape and purity,
which can't be guaranteed mechanically.)

---

## BOL005 — Triple-nested loop

**Severity:** Warning · **Likely complexity:** O(n³)

Fires once, on the innermost loop, when loops (`for`/`foreach`/`while`/`do`) nest three or more
levels deep in the same method.

```csharp
for (var i = 0; i < n; i++)
    for (var j = 0; j < n; j++)
        for (var k = 0; k < n; k++)   // BOL005: n³ iterations
            ...
```

**Why it matters:** if each level scales with input, 1,000 items already mean a billion
iterations. Triple nesting is rarely intentional.

**Not flagged:** nesting that crosses a lambda/local-function boundary.

---

## BOL006 — Redundant LINQ re-iteration *(reserved — planned for a future release)*

Will flag LINQ chains that re-enumerate the same source multiple times inside a loop
(e.g. `.Where(p).Count()` followed by `.Where(p).ToList()`). Not shipped in v1: distinguishing
cheap re-enumeration from expensive re-computation without false positives needs flow analysis.
