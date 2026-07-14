using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace BigOLens.Analyzers.Tests;

public class TripleNestedLoopAnalyzerTests
{
    [Fact]
    public Task Flags_triple_nested_for_loops_once_on_innermost()
    {
        const string source = """
            class C
            {
                void M(int n)
                {
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            {|#0:for|} (int k = 0; k < n; k++)
                            {
                            }
                        }
                    }
                }
            }
            """;
        var expected = new DiagnosticResult(TripleNestedLoopAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments(3);
        return Verify<TripleNestedLoopAnalyzer>.AnalyzerAsync(source, expected);
    }

    [Fact]
    public Task Flags_mixed_loop_kinds_nested_three_deep()
    {
        const string source = """
            class C
            {
                void M(int[] values, int n)
                {
                    foreach (var v in values)
                    {
                        while (n > 0)
                        {
                            {|BOL005:do|}
                            {
                                n--;
                            } while (n > 1);
                        }
                    }
                }
            }
            """;
        return Verify<TripleNestedLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Quadruple_nesting_reports_only_the_innermost_loop()
    {
        const string source = """
            class C
            {
                void M(int n)
                {
                    for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    for (int k = 0; k < n; k++)
                    {|#0:for|} (int l = 0; l < n; l++)
                    {
                    }
                }
            }
            """;
        var expected = new DiagnosticResult(TripleNestedLoopAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments(4);
        return Verify<TripleNestedLoopAnalyzer>.AnalyzerAsync(source, expected);
    }

    [Fact]
    public Task Does_not_flag_double_nested_loops()
    {
        const string source = """
            class C
            {
                void M(int n)
                {
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                        }
                    }
                }
            }
            """;
        return Verify<TripleNestedLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_count_nesting_across_local_function_boundary()
    {
        const string source = """
            class C
            {
                void M(int n)
                {
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            void Local()
                            {
                                for (int k = 0; k < n; k++)
                                {
                                }
                            }
                            Local();
                        }
                    }
                }
            }
            """;
        return Verify<TripleNestedLoopAnalyzer>.AnalyzerAsync(source);
    }
}
