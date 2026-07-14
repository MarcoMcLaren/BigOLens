using BigOLens.Core;
using BigOLens.Core.CurveFitting;
using BigOLens.Reporting;
using Xunit;

namespace BigOLens.Cli.Tests;

public class HtmlReportGeneratorTests
{
    private static ComplexityRunReport SampleReport()
    {
        var measurements = new[]
        {
            new BenchmarkMeasurement(100, 550.0, 0),
            new BenchmarkMeasurement(1_000, 5_100.0, 0),
            new BenchmarkMeasurement(10_000, 49_800.0, 0),
        };
        var fits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.MeanNanoseconds)).ToArray());
        var memoryFits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.AllocatedBytes)).ToArray());
        var method = new MethodComplexityReport(
            "Sample.Benchmarks.SumAll", "SumAll <fast>", measurements, fits, memoryFits, ComplexityClass.Linear);
        return new ComplexityRunReport(
            "Sample.Benchmarks",
            DateTimeOffset.UtcNow,
            [method],
            [new SkippedBenchmark("Sample.Benchmarks.AsyncOne", "Async methods are not supported in v1.")]);
    }

    [Fact]
    public void Report_is_a_single_self_contained_html_document()
    {
        var html = HtmlReportGenerator.Generate(SampleReport());

        Assert.StartsWith("<!DOCTYPE html>", html);
        // Chart.js is embedded, not linked: no external URLs of any kind.
        Assert.Contains("Chart", html);
        Assert.DoesNotContain("cdn.jsdelivr.net", html);
        Assert.DoesNotContain("<script src=", html);
        Assert.DoesNotContain("<link ", html);
        Assert.True(html.Length > 200_000, "embedded Chart.js should make the file substantial");
    }

    [Fact]
    public void Report_contains_method_data_and_verdict()
    {
        var html = HtmlReportGenerator.Generate(SampleReport());

        Assert.Contains("Sample.Benchmarks.SumAll", html);
        Assert.Contains("SumAll &lt;fast&gt;", html); // display name is HTML-escaped
        Assert.Contains("O(n)", html);
        Assert.Contains("Pass", html);
        Assert.Contains("Async methods are not supported", html);
    }

    [Fact]
    public void WriteToFile_creates_parent_directories()
    {
        var path = Path.Combine(Path.GetTempPath(), "BigOLens.Tests", Guid.NewGuid().ToString("N"), "report.html");
        try
        {
            HtmlReportGenerator.WriteToFile(SampleReport(), path);
            Assert.True(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(path)!)!, recursive: true);
            }
        }
    }
}
