using BigOLens.Core.CurveFitting;

namespace BigOLens.Core;

/// <summary>One benchmarked input size: mean time and allocated bytes per operation.</summary>
public sealed record BenchmarkMeasurement(int N, double MeanNanoseconds, double AllocatedBytes);

public enum ExpectationVerdict
{
    /// <summary>No Expected complexity was declared on the attribute.</summary>
    NotSpecified,

    /// <summary>Measured time complexity is equal to or better than the expectation.</summary>
    Pass,

    /// <summary>Measured time complexity is worse than the expectation.</summary>
    Fail,
}

/// <summary>Everything BigOLens learned about one benchmarked method.</summary>
public sealed class MethodComplexityReport
{
    public MethodComplexityReport(
        string methodId,
        string displayName,
        IReadOnlyList<BenchmarkMeasurement> measurements,
        ComplexityFitResult timeFits,
        ComplexityFitResult memoryFits,
        ComplexityClass? expected)
    {
        MethodId = methodId;
        DisplayName = displayName;
        Measurements = measurements;
        TimeFits = timeFits;
        MemoryFits = memoryFits;
        Expected = expected;
    }

    /// <summary>Stable identifier, e.g. "MyNamespace.MyBenchmarks.ContainsCheck".</summary>
    public string MethodId { get; }

    public string DisplayName { get; }

    public IReadOnlyList<BenchmarkMeasurement> Measurements { get; }

    /// <summary>Candidate curves fitted against (n, mean time).</summary>
    public ComplexityFitResult TimeFits { get; }

    /// <summary>Candidate curves fitted against (n, allocated bytes).</summary>
    public ComplexityFitResult MemoryFits { get; }

    public ComplexityClass? Expected { get; }

    /// <summary>
    /// The CI-gate verdict. Only time complexity is gated: a method passes when its
    /// best-fit time complexity is equal to or better than the declared expectation.
    /// </summary>
    public ExpectationVerdict Verdict =>
        Expected is not { } expected ? ExpectationVerdict.NotSpecified
        : TimeFits.BestFit.Class <= expected ? ExpectationVerdict.Pass
        : ExpectationVerdict.Fail;
}

/// <summary>A discovered benchmark that could not be run.</summary>
public sealed record SkippedBenchmark(string MethodId, string Reason);

/// <summary>The complete result of one `bigolens run`.</summary>
public sealed class ComplexityRunReport
{
    public ComplexityRunReport(
        string assemblyName,
        DateTimeOffset timestamp,
        IReadOnlyList<MethodComplexityReport> methods,
        IReadOnlyList<SkippedBenchmark> skipped)
    {
        AssemblyName = assemblyName;
        Timestamp = timestamp;
        Methods = methods;
        Skipped = skipped;
    }

    public string AssemblyName { get; }

    public DateTimeOffset Timestamp { get; }

    public IReadOnlyList<MethodComplexityReport> Methods { get; }

    public IReadOnlyList<SkippedBenchmark> Skipped { get; }

    /// <summary>True when any method measured worse than its declared expectation.</summary>
    public bool HasExpectationFailures => Methods.Any(m => m.Verdict == ExpectationVerdict.Fail);
}
