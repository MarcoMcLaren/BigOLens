using System.Reflection;
using System.Text.RegularExpressions;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using BigOLens.Core.CurveFitting;
using BigOLens.Core.Discovery;

namespace BigOLens.Core.Benchmarking;

public sealed record BenchmarkRunOptions
{
    /// <summary>Optional wildcard filter (* and ?) matched against the method id.</summary>
    public string? Filter { get; init; }

    /// <summary>Stream BenchmarkDotNet's own log output to the console.</summary>
    public bool Verbose { get; init; }

    /// <summary>Progress callback, e.g. "[2/5] Measuring ContainsCheck…".</summary>
    public Action<string>? Progress { get; init; }
}

/// <summary>
/// Runs every discovered benchmark through BenchmarkDotNet (in-process toolchain,
/// memory diagnoser), collects (n, time) and (n, allocated bytes) series, and fits
/// them against the candidate complexity curves.
/// </summary>
public static class BenchmarkOrchestrator
{
    public static ComplexityRunReport Run(Assembly assembly, BenchmarkRunOptions? options = null)
    {
        options ??= new BenchmarkRunOptions();
        var discovery = BenchmarkDiscovery.Discover(assembly);
        var skipped = new List<SkippedBenchmark>(discovery.Skipped);

        var selected = ApplyFilter(discovery.Benchmarks, options.Filter);
        var reports = new List<MethodComplexityReport>();

        var index = 0;
        foreach (var benchmark in selected)
        {
            index++;
            options.Progress?.Invoke($"[{index}/{selected.Count}] Measuring {benchmark.DisplayName} at sizes [{string.Join(", ", benchmark.InputSizes)}]…");

            try
            {
                var measurements = Measure(benchmark, options);
                var timeFits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.MeanNanoseconds)).ToArray());
                var memoryFits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.AllocatedBytes)).ToArray());

                reports.Add(new MethodComplexityReport(
                    benchmark.MethodId,
                    benchmark.DisplayName,
                    measurements,
                    timeFits,
                    memoryFits,
                    benchmark.Expected));
            }
            catch (Exception ex)
            {
                skipped.Add(new SkippedBenchmark(benchmark.MethodId, $"Benchmark run failed: {ex.Message}"));
            }
        }

        return new ComplexityRunReport(
            assembly.GetName().Name ?? assembly.FullName ?? "unknown",
            DateTimeOffset.UtcNow,
            reports,
            skipped);
    }

    private static IReadOnlyList<BenchmarkMeasurement> Measure(DiscoveredBenchmark benchmark, BenchmarkRunOptions options)
    {
        var instance = benchmark.Method.IsStatic
            ? null
            : Activator.CreateInstance(benchmark.Method.DeclaringType!);

        ComplexityHarness.CurrentInvoker = MethodInvokerFactory.Create(benchmark.Method, instance);
        ComplexityHarness.CurrentGenerator = CreateGenerator(benchmark);
        ComplexityHarness.CurrentSizes = benchmark.InputSizes.Distinct().OrderBy(n => n).ToArray();

        try
        {
            var summary = BenchmarkRunner.Run(typeof(ComplexityHarness), CreateConfig(options));
            return ExtractMeasurements(summary, benchmark.MethodId);
        }
        finally
        {
            ComplexityHarness.CurrentInvoker = null;
            ComplexityHarness.CurrentGenerator = null;
            ComplexityHarness.CurrentSizes = [];
        }
    }

    private static Func<int, object?[]> CreateGenerator(DiscoveredBenchmark benchmark)
    {
        if (benchmark.Generator is null)
        {
            return static _ => [];
        }

        var generatorInvoker = MethodInvokerFactory.Create(benchmark.Generator, instance: null);
        return n => (object?[])generatorInvoker([n])!;
    }

    private static IConfig CreateConfig(BenchmarkRunOptions options)
    {
        var job = Job.ShortRun
            .WithToolchain(InProcessEmitToolchain.Instance);

        var artifactsPath = Path.Combine(Path.GetTempPath(), "BigOLens", "artifacts");

        var config = ManualConfig.CreateEmpty()
            .AddJob(job)
            .AddColumnProvider(DefaultColumnProviders.Instance)
            .WithArtifactsPath(artifactsPath)
            // User assemblies are frequently Debug builds; growth-curve shape survives
            // missing optimizations, so don't hard-fail the way stock BenchmarkDotNet does.
            .WithOptions(ConfigOptions.DisableOptimizationsValidator)
            .WithOptions(ConfigOptions.DisableLogFile);

        config = options.Verbose
            ? config.AddLogger(ConsoleLogger.Default)
            : config.AddLogger(NullLogger.Instance);

        return config;
    }

    private static IReadOnlyList<BenchmarkMeasurement> ExtractMeasurements(Summary summary, string methodId)
    {
        if (summary.HasCriticalValidationErrors)
        {
            var errors = string.Join("; ", summary.ValidationErrors.Select(e => e.Message));
            throw new InvalidOperationException($"BenchmarkDotNet validation failed: {errors}");
        }

        var measurements = new List<BenchmarkMeasurement>();
        foreach (var benchmarkCase in summary.BenchmarksCases)
        {
            var n = (int)benchmarkCase.Parameters["N"]!;
            var report = summary[benchmarkCase];
            if (report?.ResultStatistics is not { } statistics)
            {
                throw new InvalidOperationException(
                    $"No measurements produced for {methodId} at n={n}. " +
                    "The method may have thrown; run with --verbose for BenchmarkDotNet output.");
            }

            var allocated = report.GcStats.GetBytesAllocatedPerOperation(benchmarkCase) ?? 0;
            measurements.Add(new BenchmarkMeasurement(n, statistics.Mean, allocated));
        }

        return measurements.OrderBy(m => m.N).ToArray();
    }

    private static IReadOnlyList<DiscoveredBenchmark> ApplyFilter(IReadOnlyList<DiscoveredBenchmark> benchmarks, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return benchmarks;
        }

        var pattern = "^" + Regex.Escape(filter).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
        var regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return benchmarks.Where(b => regex.IsMatch(b.MethodId) || regex.IsMatch(b.Method.Name)).ToArray();
    }
}
