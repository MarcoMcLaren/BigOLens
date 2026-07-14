using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace BigOLens.Analyzers.Tests;

public class LinearLookupInLoopAnalyzerTests
{
    [Fact]
    public Task Flags_list_contains_inside_foreach_with_mechanism_message()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(int[] ids, List<int> seen)
                {
                    foreach (var id in ids)
                    {
                        if (seen.{|#0:Contains|}(id))
                        {
                        }
                    }
                }
            }
            """;
        var expected = new DiagnosticResult(LinearLookupInLoopAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("seen", "Contains", "List<int>");
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source, expected);
    }

    [Fact]
    public Task Flags_list_indexof_and_remove_inside_while()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(List<string> items)
                {
                    while (items.Count > 0)
                    {
                        var i = items.{|BOL002:IndexOf|}("x");
                        items.{|BOL002:Remove|}("x");
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_linq_any_with_predicate_on_list_inside_loop()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Linq;

            class C
            {
                void M(int[] ids, List<int> seen)
                {
                    foreach (var id in ids)
                    {
                        if (seen.{|BOL002:Any|}(s => s == id))
                        {
                        }
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_where_first_chain_on_array_inside_loop()
    {
        const string source = """
            using System.Linq;

            class C
            {
                void M(int[] ids, string[] names)
                {
                    foreach (var id in ids)
                    {
                        var name = names.Where(n => n.Length == id).{|BOL002:FirstOrDefault|}();
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_hashset_contains_inside_loop()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(int[] ids, HashSet<int> seen)
                {
                    foreach (var id in ids)
                    {
                        if (seen.Contains(id))
                        {
                        }
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_dictionary_lookups_inside_loop()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                void M(int[] ids, Dictionary<int, string> map)
                {
                    foreach (var id in ids)
                    {
                        if (map.ContainsKey(id))
                        {
                        }
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_contains_outside_any_loop()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                bool M(List<int> seen, int id) => seen.Contains(id);
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_parameterless_any_inside_loop()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Linq;

            class C
            {
                void M(int[] ids, List<int> seen)
                {
                    foreach (var id in ids)
                    {
                        if (seen.Any())
                        {
                        }
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_contains_inside_deferred_lambda_within_loop()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(int[] ids, List<int> seen)
                {
                    foreach (var id in ids)
                    {
                        Func<bool> lazy = () => seen.Contains(id);
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_user_defined_contains_on_custom_type()
    {
        const string source = """
            class Custom
            {
                public bool Contains(int value) => false;
            }

            class C
            {
                void M(int[] ids, Custom custom)
                {
                    foreach (var id in ids)
                    {
                        if (custom.Contains(id))
                        {
                        }
                    }
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer>.AnalyzerAsync(source);
    }
}
