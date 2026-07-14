using Xunit;

namespace BigOLens.Analyzers.Tests;

public class NestedLoopSameCollectionAnalyzerTests
{
    [Fact]
    public Task Flags_foreach_nested_in_foreach_over_same_list()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    foreach (var a in items)
                    {
                        foreach (var b in {|BOL001:items|})
                        {
                        }
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_for_nested_in_for_bounded_by_same_list()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        for (int j = 0; {|BOL001:j < items.Count|}; j++)
                        {
                        }
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_foreach_nested_in_for_over_same_array()
    {
        const string source = """
            class C
            {
                void M(int[] values)
                {
                    for (int i = 0; i < values.Length; i++)
                    {
                        foreach (var v in {|BOL001:values|})
                        {
                        }
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_loops_over_different_collections()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> outer, List<int> inner)
                {
                    foreach (var a in outer)
                    {
                        foreach (var b in inner)
                        {
                        }
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_sequential_loops_over_same_collection()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    foreach (var a in items)
                    {
                    }

                    foreach (var b in items)
                    {
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_loop_inside_lambda_within_outer_loop()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    foreach (var a in items)
                    {
                        Action lazy = () =>
                        {
                            foreach (var b in items)
                            {
                            }
                        };
                    }
                }
            }
            """;
        return Verify<NestedLoopSameCollectionAnalyzer>.AnalyzerAsync(source);
    }
}
