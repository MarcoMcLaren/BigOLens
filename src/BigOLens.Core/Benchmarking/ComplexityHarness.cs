using BenchmarkDotNet.Attributes;

namespace BigOLens.Core.Benchmarking;

/// <summary>
/// The single BenchmarkDotNet benchmark class through which every user method runs.
/// The orchestrator points the static registry at one target method at a time and
/// runs this class with the in-process toolchain (same process, so statics are
/// visible to BenchmarkDotNet's generated runner).
/// </summary>
[MemoryDiagnoser]
public class ComplexityHarness
{
    // Set by BenchmarkOrchestrator before each run. Static because BenchmarkDotNet
    // instantiates this class itself and we must smuggle the target in from outside.
    internal static Func<object?[], object?>? CurrentInvoker;
    internal static Func<int, object?[]>? CurrentGenerator;
    internal static int[] CurrentSizes = [];

    private object?[] _arguments = [];

    public static IEnumerable<int> Sizes => CurrentSizes;

    [ParamsSource(nameof(Sizes))]
    public int N { get; set; }

    /// <summary>Builds the input outside the measurement window.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _arguments = CurrentGenerator!(N);
    }

    [Benchmark]
    public object? Run() => CurrentInvoker!(_arguments);
}
