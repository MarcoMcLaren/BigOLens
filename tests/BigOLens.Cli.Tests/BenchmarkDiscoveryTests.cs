using BigOLens.Core;
using BigOLens.Core.Discovery;
using BigOLens.Testing;
using Xunit;

namespace BigOLens.Cli.Tests;

public class BenchmarkDiscoveryTests
{
    private static readonly DiscoveryResult Result = BenchmarkDiscovery.Discover(typeof(BenchmarkDiscoveryTests).Assembly);

    private static DiscoveredBenchmark Find(string methodName) =>
        Assert.Single(Result.Benchmarks, b => b.Method.Name == methodName);

    private static SkippedBenchmark FindSkipped(string methodName) =>
        Assert.Single(Result.Skipped, s => s.MethodId.EndsWith("." + methodName, StringComparison.Ordinal));

    [Fact]
    public void Discovers_valid_benchmark_with_generator()
    {
        var benchmark = Find(nameof(DiscoveryFixtures.WithGenerator));

        Assert.NotNull(benchmark.Generator);
        Assert.Equal([10, 100, 1000], benchmark.InputSizes);
        Assert.Equal(ComplexityClass.Linear, benchmark.Expected);
        Assert.Equal("Fancy name", benchmark.DisplayName);
    }

    [Fact]
    public void Discovers_parameterless_benchmark_without_generator()
    {
        var benchmark = Find(nameof(DiscoveryFixtures.NoParameters));

        Assert.Null(benchmark.Generator);
        Assert.Null(benchmark.Expected);
    }

    [Fact]
    public void Skips_async_methods_with_explanation()
    {
        var skipped = FindSkipped(nameof(DiscoveryFixtures.AsyncMethod));

        Assert.Contains("not supported", skipped.Reason);
    }

    [Fact]
    public void Skips_parameterized_method_without_generator_and_names_the_fix()
    {
        var skipped = FindSkipped(nameof(DiscoveryFixtures.MissingGenerator));

        Assert.Contains("ComplexityGenerator", skipped.Reason);
    }

    [Fact]
    public void Skips_too_few_input_sizes()
    {
        var skipped = FindSkipped(nameof(DiscoveryFixtures.TooFewSizes));

        Assert.Contains("3 distinct sizes", skipped.Reason);
    }

    [Fact]
    public void Skips_unparseable_expected_complexity()
    {
        var skipped = FindSkipped(nameof(DiscoveryFixtures.BadExpected));

        Assert.Contains("O(n!)", skipped.Reason);
    }

    [Fact]
    public void Skips_generator_with_wrong_signature()
    {
        var skipped = FindSkipped(nameof(DiscoveryFixtures.BadGeneratorSignature));

        Assert.Contains("int parameter", skipped.Reason);
    }

    [Fact]
    public void Undecorated_methods_are_ignored()
    {
        Assert.DoesNotContain(Result.Benchmarks, b => b.Method.Name == nameof(DiscoveryFixtures.NotABenchmark));
        Assert.DoesNotContain(Result.Skipped, s => s.MethodId.Contains(nameof(DiscoveryFixtures.NotABenchmark)));
    }
}

public class DiscoveryFixtures
{
    [ComplexityBenchmark(InputSizes = [10, 100, 1000], Expected = "O(n)", DisplayName = "Fancy name")]
    public int WithGenerator(List<int> data) => data.Sum();

    [ComplexityGenerator(nameof(WithGenerator))]
    public static object[] GenerateForWithGenerator(int n) => [Enumerable.Range(0, n).ToList()];

    [ComplexityBenchmark(InputSizes = [10, 100, 1000])]
    public int NoParameters() => 42;

    [ComplexityBenchmark(InputSizes = [10, 100, 1000])]
    public Task AsyncMethod() => Task.CompletedTask;

    [ComplexityBenchmark(InputSizes = [10, 100, 1000])]
    public int MissingGenerator(List<int> data) => data.Count;

    [ComplexityBenchmark(InputSizes = [10, 10, 10])]
    public int TooFewSizes() => 0;

    [ComplexityBenchmark(InputSizes = [10, 100, 1000], Expected = "O(n!)")]
    public int BadExpected() => 0;

    [ComplexityBenchmark(InputSizes = [10, 100, 1000])]
    public int BadGeneratorSignature(List<int> data) => data.Count;

    [ComplexityGenerator(nameof(BadGeneratorSignature))]
    public static object[] WrongSignature(long n) => [];

    public int NotABenchmark(List<int> data) => data.Count;
}
