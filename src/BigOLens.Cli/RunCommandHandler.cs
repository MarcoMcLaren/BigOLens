using System.Diagnostics;
using BigOLens.Core.Benchmarking;
using BigOLens.Core.Discovery;
using BigOLens.Reporting;

namespace BigOLens.Cli;

public sealed record RunArguments
{
    public string? AssemblyPath { get; init; }
    public string? ProjectPath { get; init; }
    public string OutputPath { get; init; } = "bigolens-report.html";
    public string? Filter { get; init; }
    public bool Verbose { get; init; }
}

/// <summary>
/// Executes `bigolens run`. Exit codes: 0 = success, 1 = usage/run error,
/// 2 = a method's measured complexity was worse than its declared expectation.
/// </summary>
public static class RunCommandHandler
{
    public const int ExitSuccess = 0;
    public const int ExitError = 1;
    public const int ExitExpectationFailed = 2;

    public static int Execute(RunArguments args, TextWriter output, TextWriter error)
    {
        string assemblyPath;
        if (args.AssemblyPath is not null && args.ProjectPath is not null)
        {
            error.WriteLine("Specify either --assembly or --project, not both.");
            return ExitError;
        }
        else if (args.AssemblyPath is not null)
        {
            assemblyPath = args.AssemblyPath;
        }
        else if (args.ProjectPath is not null)
        {
            var built = BuildProject(args.ProjectPath, output, error);
            if (built is null)
            {
                return ExitError;
            }

            assemblyPath = built;
        }
        else
        {
            error.WriteLine("Specify --assembly <path-to-dll> or --project <path-to-csproj>.");
            return ExitError;
        }

        if (!File.Exists(assemblyPath))
        {
            error.WriteLine($"Assembly not found: {Path.GetFullPath(assemblyPath)}");
            return ExitError;
        }

        var assembly = BenchmarkAssemblyLoader.Load(assemblyPath);
        var report = BenchmarkOrchestrator.Run(assembly, new BenchmarkRunOptions
        {
            Filter = args.Filter,
            Verbose = args.Verbose,
            Progress = message => output.WriteLine(message),
        });

        output.Write(ConsoleReportWriter.Format(report));

        if (report.Methods.Count == 0)
        {
            error.WriteLine(
                "No runnable [ComplexityBenchmark] methods found. " +
                "Check the skipped list above, your --filter, and that the assembly references BigOLens.Testing.");
            return ExitError;
        }

        HtmlReportGenerator.WriteToFile(report, args.OutputPath);
        output.WriteLine($"HTML report written to {Path.GetFullPath(args.OutputPath)}");

        if (report.HasExpectationFailures)
        {
            error.WriteLine("One or more methods measured worse than their expected complexity.");
            return ExitExpectationFailed;
        }

        return ExitSuccess;
    }

    /// <summary>Builds the project in Release and returns its output assembly path.</summary>
    private static string? BuildProject(string projectPath, TextWriter output, TextWriter error)
    {
        if (!File.Exists(projectPath))
        {
            error.WriteLine($"Project not found: {Path.GetFullPath(projectPath)}");
            return null;
        }

        output.WriteLine($"Building {Path.GetFileName(projectPath)} (Release)…");
        if (RunDotnet($"build \"{projectPath}\" -c Release --nologo -v quiet", out _, error) != 0)
        {
            error.WriteLine("Build failed.");
            return null;
        }

        // Evaluation-only MSBuild query; the build above already produced the output.
        if (RunDotnet($"msbuild \"{projectPath}\" -getProperty:TargetPath -p:Configuration=Release", out var targetPath, error) != 0
            || string.IsNullOrWhiteSpace(targetPath))
        {
            error.WriteLine("Could not determine the project's output assembly (TargetPath).");
            return null;
        }

        return targetPath.Trim();
    }

    private static int RunDotnet(string arguments, out string stdout, TextWriter error)
    {
        var psi = new ProcessStartInfo("dotnet", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)!;
        stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 && stderr.Length > 0)
        {
            error.WriteLine(stderr);
        }

        return process.ExitCode;
    }
}
