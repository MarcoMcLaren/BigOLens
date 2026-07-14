using BigOLens.Core;
using BigOLens.Core.Benchmarking;
using BigOLens.Testing;
using Xunit;

namespace BigOLens.Cli.Tests;

public class BenchmarkOrchestratorTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void Measures_a_linear_method_end_to_end()
    {
        var report = BenchmarkOrchestrator.Run(
            typeof(OrchestratorFixture).Assembly,
            new BenchmarkRunOptions { Filter = nameof(OrchestratorFixture.SumAll) });

        var method = Assert.Single(report.Methods);
        Assert.Equal(3, method.Measurements.Count);
        Assert.Equal([256, 4096, 65536], method.Measurements.Select(m => m.N).ToArray());

        // Time must grow with n — the largest input must be meaningfully slower than the smallest.
        Assert.True(
            method.Measurements[^1].MeanNanoseconds > method.Measurements[0].MeanNanoseconds * 10,
            $"expected clear growth, got {string.Join(", ", method.Measurements.Select(m => $"{m.N}:{m.MeanNanoseconds:F1}ns"))}");

        // O(n) is expected; allow the fitter one class of slack in noisy CI environments.
        Assert.InRange(
            method.TimeFits.BestFit.Class,
            ComplexityClass.Linear,
            ComplexityClass.Linearithmic);

        Assert.Equal(ExpectationVerdict.NotSpecified, method.Verdict);
    }

    [Fact]
    public void Filter_excludes_non_matching_benchmarks()
    {
        var report = BenchmarkOrchestrator.Run(
            typeof(OrchestratorFixture).Assembly,
            new BenchmarkRunOptions { Filter = "NoSuchBenchmark*" });

        Assert.Empty(report.Methods);
    }
}

public class OrchestratorFixture
{
    [ComplexityBenchmark(InputSizes = [256, 4096, 65536])]
    public long SumAll(int[] data)
    {
        long sum = 0;
        for (var i = 0; i < data.Length; i++)
        {
            sum += data[i];
        }

        return sum;
    }

    [ComplexityGenerator(nameof(SumAll))]
    public static object[] GenerateSumAll(int n) => [Enumerable.Range(0, n).ToArray()];
}
