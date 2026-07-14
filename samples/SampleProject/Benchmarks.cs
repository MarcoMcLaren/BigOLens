using BigOLens.Testing;

namespace SampleProject;

/// <summary>
/// Sample benchmarks demonstrating the bigolens empirical pipeline:
///   dotnet run --project ../../src/BigOLens.Cli -- run --assembly bin/Release/net10.0/SampleProject.dll
/// Four methods with distinct true complexities: O(1), O(n), O(n²), and a
/// "hidden" O(n²) that looks innocent but hides a linear scan in a loop.
/// </summary>
public class Benchmarks
{
    // ---- O(1): dictionary lookup -------------------------------------------------

    [ComplexityBenchmark(InputSizes = new[] { 1_000, 10_000, 100_000, 1_000_000 }, Expected = "O(1)")]
    public bool DictionaryLookup(Dictionary<int, string> map, int key) => map.ContainsKey(key);

    [ComplexityGenerator(nameof(DictionaryLookup))]
    public static object[] GenerateDictionaryLookup(int n)
    {
        var map = new Dictionary<int, string>(n);
        for (var i = 0; i < n; i++)
        {
            map[i] = "value";
        }

        return [map, n - 1];
    }

    // ---- O(n): linear sum --------------------------------------------------------

    [ComplexityBenchmark(InputSizes = new[] { 1_000, 10_000, 100_000, 1_000_000 }, Expected = "O(n)")]
    public long SumAll(int[] values)
    {
        long sum = 0;
        for (var i = 0; i < values.Length; i++)
        {
            sum += values[i];
        }

        return sum;
    }

    [ComplexityGenerator(nameof(SumAll))]
    public static object[] GenerateSumAll(int n) => [Enumerable.Range(0, n).ToArray()];

    // ---- O(n²): bubble sort ------------------------------------------------------

    /// <remarks>No early-exit, so the cost is n² regardless of input order.</remarks>
    [ComplexityBenchmark(InputSizes = new[] { 64, 256, 1_024, 4_096 }, Expected = "O(n^2)")]
    public void BubbleSort(int[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            for (var j = 0; j < values.Length - 1; j++)
            {
                if (values[j] > values[j + 1])
                {
                    (values[j], values[j + 1]) = (values[j + 1], values[j]);
                }
            }
        }
    }

    [ComplexityGenerator(nameof(BubbleSort))]
    public static object[] GenerateBubbleSort(int n)
    {
        var random = new Random(42);
        return [Enumerable.Range(0, n).OrderBy(_ => random.Next()).ToArray()];
    }

    // ---- Hidden O(n²): List.Contains inside a loop --------------------------------
    // Looks like a single pass, but result.Contains scans the growing list every
    // iteration. The static analyzer flags this line (BOL002); the empirical run
    // proves it measures as O(n²).

    [ComplexityBenchmark(InputSizes = new[] { 64, 256, 1_024, 4_096 })]
    public List<int> Deduplicate(List<int> values)
    {
        var result = new List<int>();
        foreach (var value in values)
        {
            if (!result.Contains(value))
            {
                result.Add(value);
            }
        }

        return result;
    }

    [ComplexityGenerator(nameof(Deduplicate))]
    public static object[] GenerateDeduplicate(int n) => [Enumerable.Range(0, n).ToList()];
}
