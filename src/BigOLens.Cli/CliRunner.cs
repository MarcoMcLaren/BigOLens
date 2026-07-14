using System.CommandLine;

namespace BigOLens.Cli;

public static class CliRunner
{
    public static int Run(string[] args)
    {
        var assemblyOption = new Option<string?>("--assembly", "-a")
        {
            Description = "Path to a built assembly (.dll) containing [ComplexityBenchmark] methods.",
        };
        var projectOption = new Option<string?>("--project", "-p")
        {
            Description = "Path to a .csproj; it is built in Release and its output assembly is used.",
        };
        var outputOption = new Option<string>("--output", "-o")
        {
            Description = "Path for the self-contained HTML report.",
            DefaultValueFactory = _ => "bigolens-report.html",
        };
        var filterOption = new Option<string?>("--filter", "-f")
        {
            Description = "Only run benchmarks whose method name or full id matches this wildcard pattern (* and ?).",
        };
        var verboseOption = new Option<bool>("--verbose", "-v")
        {
            Description = "Stream BenchmarkDotNet's own log output.",
        };

        var runCommand = new Command(
            "run",
            "Measure [ComplexityBenchmark] methods at increasing input sizes and fit time + memory against Big O curves.")
        {
            assemblyOption,
            projectOption,
            outputOption,
            filterOption,
            verboseOption,
        };

        runCommand.SetAction(parseResult => RunCommandHandler.Execute(
            new RunArguments
            {
                AssemblyPath = parseResult.GetValue(assemblyOption),
                ProjectPath = parseResult.GetValue(projectOption),
                OutputPath = parseResult.GetValue(outputOption)!,
                Filter = parseResult.GetValue(filterOption),
                Verbose = parseResult.GetValue(verboseOption),
            },
            Console.Out,
            Console.Error));

        var rootCommand = new RootCommand("BigOLens — empirical Big O complexity analysis for .NET.")
        {
            runCommand,
        };

        return rootCommand.Parse(args).Invoke();
    }
}
