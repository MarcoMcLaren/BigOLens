using Xunit;

namespace BigOLens.Analyzers.Tests;

public class ExponentialRecursionAnalyzerTests
{
    [Fact]
    public Task Flags_naive_fibonacci()
    {
        const string source = """
            class C
            {
                long {|BOL004:Fib|}(int n)
                {
                    if (n <= 1)
                    {
                        return n;
                    }
                    return Fib(n - 1) + Fib(n - 2);
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_fibonacci_written_as_conditional_expression()
    {
        const string source = """
            class C
            {
                long {|BOL004:Fib|}(int n) => n <= 1 ? n : Fib(n - 1) + Fib(n - 2);
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_recursive_local_function()
    {
        const string source = """
            class C
            {
                long M(int n)
                {
                    long {|BOL004:Fib|}(int k) => k <= 1 ? k : Fib(k - 1) + Fib(k - 2);
                    return Fib(n);
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_single_recursion()
    {
        const string source = """
            class C
            {
                long Factorial(int n)
                {
                    if (n <= 1)
                    {
                        return 1;
                    }
                    return n * Factorial(n - 1);
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_self_calls_in_mutually_exclusive_if_else_branches()
    {
        const string source = """
            class C
            {
                int Search(int[] sorted, int target, int lo, int hi)
                {
                    if (lo > hi)
                    {
                        return -1;
                    }
                    int mid = (lo + hi) / 2;
                    if (sorted[mid] < target)
                    {
                        return Search(sorted, target, mid + 1, hi);
                    }
                    else
                    {
                        return Search(sorted, target, lo, mid - 1);
                    }
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_self_calls_in_conditional_expression_arms()
    {
        const string source = """
            class C
            {
                int Search(int[] sorted, int target, int lo, int hi)
                {
                    int mid = (lo + hi) / 2;
                    return sorted[mid] < target
                        ? Search(sorted, target, mid + 1, hi)
                        : Search(sorted, target, lo, mid - 1);
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_memoized_fibonacci()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                private readonly Dictionary<int, long> _cache = new Dictionary<int, long>();

                long Fib(int n)
                {
                    if (n <= 1)
                    {
                        return n;
                    }
                    if (_cache.TryGetValue(n, out var cached))
                    {
                        return cached;
                    }
                    var result = Fib(n - 1) + Fib(n - 2);
                    _cache[n] = result;
                    return result;
                }
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_non_recursive_method()
    {
        const string source = """
            class C
            {
                int Add(int a, int b) => a + b;
            }
            """;
        return Verify<ExponentialRecursionAnalyzer>.AnalyzerAsync(source);
    }
}
