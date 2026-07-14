using BigOLens.Cli;
using BigOLens.Core;
using BigOLens.Core.CurveFitting;
using Xunit;

namespace BigOLens.Cli.Tests;

public class RunCommandHandlerTests
{
    [Fact]
    public void No_assembly_or_project_is_a_usage_error()
    {
        var error = new StringWriter();

        var exitCode = RunCommandHandler.Execute(new RunArguments(), TextWriter.Null, error);

        Assert.Equal(RunCommandHandler.ExitError, exitCode);
        Assert.Contains("--assembly", error.ToString());
    }

    [Fact]
    public void Both_assembly_and_project_is_a_usage_error()
    {
        var error = new StringWriter();

        var exitCode = RunCommandHandler.Execute(
            new RunArguments { AssemblyPath = "a.dll", ProjectPath = "b.csproj" },
            TextWriter.Null,
            error);

        Assert.Equal(RunCommandHandler.ExitError, exitCode);
        Assert.Contains("not both", error.ToString());
    }

    [Fact]
    public void Missing_assembly_file_is_an_error()
    {
        var error = new StringWriter();

        var exitCode = RunCommandHandler.Execute(
            new RunArguments { AssemblyPath = Path.Combine(Path.GetTempPath(), "does-not-exist-bigolens.dll") },
            TextWriter.Null,
            error);

        Assert.Equal(RunCommandHandler.ExitError, exitCode);
        Assert.Contains("not found", error.ToString());
    }

    [Fact]
    public void Cli_parses_run_arguments()
    {
        // Unknown-option and missing-command paths go through System.CommandLine.
        var exitCode = CliRunner.Run(["run", "--no-such-option"]);

        Assert.NotEqual(0, exitCode);
    }
}

public class ConsoleReportWriterTests
{
    [Fact]
    public void Formats_summary_table_with_verdicts_and_candidates()
    {
        var measurements = new[]
        {
            new BenchmarkMeasurement(100, 500.0, 1_600),
            new BenchmarkMeasurement(1_000, 5_000.0, 16_000),
            new BenchmarkMeasurement(10_000, 50_000.0, 160_000),
        };
        var fits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.MeanNanoseconds)).ToArray());
        var memFits = CurveFitter.Fit(measurements.Select(m => new DataPoint(m.N, m.AllocatedBytes)).ToArray());
        var report = new ComplexityRunReport(
            "Demo",
            DateTimeOffset.UtcNow,
            [new MethodComplexityReport("Demo.T.Sum", "Sum", measurements, fits, memFits, ComplexityClass.Linear)],
            [new SkippedBenchmark("Demo.T.Async", "Async methods are not supported in v1.")]);

        var text = ConsoleReportWriter.Format(report);

        Assert.Contains("Sum", text);
        Assert.Contains("O(n)", text);
        Assert.Contains("PASS", text);
        Assert.Contains("R²=", text);
        Assert.Contains("Demo.T.Async", text);
    }
}
