using BigOLens.Core;
using BigOLens.Core.CurveFitting;
using Xunit;

namespace BigOLens.Core.Tests;

public class ExpectationVerdictTests
{
    private static MethodComplexityReport Report(ComplexityClass measuredTime, ComplexityClass? expected)
    {
        var fits = new ComplexityFitResult([new CurveFit(measuredTime, 1.0, 0.999)]);
        var measurements = new[] { new BenchmarkMeasurement(100, 1, 0), new BenchmarkMeasurement(1000, 10, 0) };
        return new MethodComplexityReport("T.M", "M", measurements, fits, fits, expected);
    }

    [Fact]
    public void No_expectation_yields_not_specified()
    {
        Assert.Equal(ExpectationVerdict.NotSpecified, Report(ComplexityClass.Quadratic, expected: null).Verdict);
    }

    [Fact]
    public void Measured_equal_to_expected_passes()
    {
        Assert.Equal(ExpectationVerdict.Pass, Report(ComplexityClass.Linear, ComplexityClass.Linear).Verdict);
    }

    [Fact]
    public void Measured_better_than_expected_passes()
    {
        Assert.Equal(ExpectationVerdict.Pass, Report(ComplexityClass.Logarithmic, ComplexityClass.Linear).Verdict);
    }

    [Fact]
    public void Measured_worse_than_expected_fails()
    {
        Assert.Equal(ExpectationVerdict.Fail, Report(ComplexityClass.Quadratic, ComplexityClass.Linear).Verdict);
    }

    [Fact]
    public void Run_report_flags_expectation_failures()
    {
        var failing = Report(ComplexityClass.Quadratic, ComplexityClass.Linear);
        var passing = Report(ComplexityClass.Linear, ComplexityClass.Linear);

        var report = new ComplexityRunReport("Sample", DateTimeOffset.UtcNow, [passing, failing], []);

        Assert.True(report.HasExpectationFailures);
    }
}
