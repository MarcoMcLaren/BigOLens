using System.Reflection;
using BigOLens.Testing;

namespace BigOLens.Core.Discovery;

/// <summary>A validated, runnable benchmark found in a user assembly.</summary>
public sealed record DiscoveredBenchmark(
    MethodInfo Method,
    MethodInfo? Generator,
    int[] InputSizes,
    ComplexityClass? Expected,
    string MethodId,
    string DisplayName);

public sealed class DiscoveryResult
{
    public DiscoveryResult(IReadOnlyList<DiscoveredBenchmark> benchmarks, IReadOnlyList<SkippedBenchmark> skipped)
    {
        Benchmarks = benchmarks;
        Skipped = skipped;
    }

    public IReadOnlyList<DiscoveredBenchmark> Benchmarks { get; }

    public IReadOnlyList<SkippedBenchmark> Skipped { get; }
}

/// <summary>
/// Finds [ComplexityBenchmark] methods in an assembly via reflection and validates
/// them (generator wiring, input sizes, async support, constructability). Invalid
/// candidates are reported as skipped with an actionable reason, never thrown.
/// </summary>
public static class BenchmarkDiscovery
{
    public static DiscoveryResult Discover(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var benchmarks = new List<DiscoveredBenchmark>();
        var skipped = new List<SkippedBenchmark>();

        foreach (var type in GetLoadableTypes(assembly))
        {
            foreach (var method in type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                var attribute = method.GetCustomAttribute<ComplexityBenchmarkAttribute>();
                if (attribute is null)
                {
                    continue;
                }

                var methodId = $"{type.FullName}.{method.Name}";
                var reason = Validate(type, method, attribute, out var generator);
                if (reason is not null)
                {
                    skipped.Add(new SkippedBenchmark(methodId, reason));
                    continue;
                }

                ComplexityClass? expected = null;
                if (attribute.Expected is { } expectedText)
                {
                    if (!ComplexityModel.TryParse(expectedText, out var parsed))
                    {
                        skipped.Add(new SkippedBenchmark(
                            methodId,
                            $"Expected complexity '{expectedText}' is not recognized. Use e.g. \"O(n)\", \"O(n log n)\", \"O(n^2)\"."));
                        continue;
                    }

                    expected = parsed;
                }

                benchmarks.Add(new DiscoveredBenchmark(
                    method,
                    generator,
                    attribute.InputSizes,
                    expected,
                    methodId,
                    attribute.DisplayName ?? method.Name));
            }
        }

        return new DiscoveryResult(
            benchmarks.OrderBy(b => b.MethodId, StringComparer.Ordinal).ToArray(),
            skipped.OrderBy(s => s.MethodId, StringComparer.Ordinal).ToArray());
    }

    private static string? Validate(
        Type type,
        MethodInfo method,
        ComplexityBenchmarkAttribute attribute,
        out MethodInfo? generator)
    {
        generator = null;

        if (IsAsync(method))
        {
            return "Async methods are not supported in v1. Benchmark a synchronous wrapper instead.";
        }

        if (method.IsAbstract || method.IsGenericMethodDefinition || type.IsGenericTypeDefinition)
        {
            return "Benchmark methods must be concrete and non-generic.";
        }

        if (attribute.InputSizes is null || attribute.InputSizes.Distinct().Count() < 3)
        {
            return "InputSizes must contain at least 3 distinct sizes for a meaningful curve fit.";
        }

        if (attribute.InputSizes.Any(n => n <= 0))
        {
            return "InputSizes must all be positive.";
        }

        if (!method.IsStatic && type.GetConstructor(Type.EmptyTypes) is null)
        {
            return $"Type '{type.FullName}' needs a public parameterless constructor to run instance benchmarks.";
        }

        generator = FindGenerator(type, method.Name);
        if (method.GetParameters().Length > 0)
        {
            if (generator is null)
            {
                return $"Method takes parameters but no generator was found. Add a static method marked " +
                       $"[ComplexityGenerator(nameof({method.Name}))] with signature 'static object[] Generate(int n)'.";
            }

            var generatorError = ValidateGenerator(generator);
            if (generatorError is not null)
            {
                return generatorError;
            }
        }

        return null;
    }

    private static MethodInfo? FindGenerator(Type type, string targetMethodName)
    {
        return type
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .FirstOrDefault(m =>
                m.GetCustomAttribute<ComplexityGeneratorAttribute>() is { } g &&
                string.Equals(g.TargetMethodName, targetMethodName, StringComparison.Ordinal));
    }

    private static string? ValidateGenerator(MethodInfo generator)
    {
        var parameters = generator.GetParameters();
        if (parameters.Length != 1 || parameters[0].ParameterType != typeof(int))
        {
            return $"Generator '{generator.Name}' must take exactly one int parameter (the input size n).";
        }

        if (!typeof(object[]).IsAssignableFrom(generator.ReturnType))
        {
            return $"Generator '{generator.Name}' must return object[] (the benchmark method's arguments).";
        }

        return null;
    }

    private static bool IsAsync(MethodInfo method)
    {
        var returnType = method.ReturnType;
        if (typeof(Task).IsAssignableFrom(returnType))
        {
            return true;
        }

        if (returnType == typeof(ValueTask) ||
            (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)))
        {
            return true;
        }

        return false;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }
}
