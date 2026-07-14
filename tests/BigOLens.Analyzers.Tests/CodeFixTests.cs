using BigOLens.Analyzers.CodeFixes;
using Xunit;

namespace BigOLens.Analyzers.Tests;

public class UseHashSetCodeFixTests
{
    [Fact]
    public Task Swaps_list_to_hashset_when_only_add_and_contains_are_used()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                bool M(int[] ids)
                {
                    List<int> seen = new List<int>();
                    foreach (var id in ids)
                    {
                        if (seen.{|BOL002:Contains|}(id))
                        {
                            return true;
                        }
                        seen.Add(id);
                    }
                    return false;
                }
            }
            """;
        const string fixedSource = """
            using System.Collections.Generic;

            class C
            {
                bool M(int[] ids)
                {
                    HashSet<int> seen = new HashSet<int>();
                    foreach (var id in ids)
                    {
                        if (seen.Contains(id))
                        {
                            return true;
                        }
                        seen.Add(id);
                    }
                    return false;
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer, UseHashSetCodeFixProvider>.CodeFixAsync(source, fixedSource);
    }

    [Fact]
    public Task Offers_no_fix_when_list_is_also_indexed()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                int M(int[] ids)
                {
                    List<int> seen = new List<int>();
                    foreach (var id in ids)
                    {
                        if (seen.{|BOL002:Contains|}(id))
                        {
                            return seen[0];
                        }
                        seen.Add(id);
                    }
                    return -1;
                }
            }
            """;
        // The diagnostic stays, but no automatic fix is safe here (indexing needs order).
        return Verify<LinearLookupInLoopAnalyzer, UseHashSetCodeFixProvider>.CodeFixAsync(source, source);
    }

    [Fact]
    public Task Offers_no_fix_for_parameters_it_does_not_own()
    {
        const string source = """
            using System.Collections.Generic;

            class C
            {
                bool M(int[] ids, List<int> seen)
                {
                    foreach (var id in ids)
                    {
                        if (seen.{|BOL002:Contains|}(id))
                        {
                            return true;
                        }
                    }
                    return false;
                }
            }
            """;
        return Verify<LinearLookupInLoopAnalyzer, UseHashSetCodeFixProvider>.CodeFixAsync(source, source);
    }
}

public class UseStringBuilderCodeFixTests
{
    [Fact]
    public Task Rewrites_string_accumulator_to_stringbuilder()
    {
        const string source = """
            class C
            {
                string M(string[] parts)
                {
                    string result = "";
                    foreach (var part in parts)
                    {
                        {|BOL003:result += part|};
                    }
                    return result;
                }
            }
            """;
        const string fixedSource = """
            using System.Text;

            class C
            {
                string M(string[] parts)
                {
                    var result = new StringBuilder();
                    foreach (var part in parts)
                    {
                        result.Append(part);
                    }
                    return result.ToString();
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer, UseStringBuilderCodeFixProvider>.CodeFixAsync(source, fixedSource);
    }

    [Fact]
    public Task Rewrites_self_assignment_form_and_seeds_initial_value()
    {
        const string source = """
            class C
            {
                string M(int count, string seed)
                {
                    string result = seed;
                    for (int i = 0; i < count; i++)
                    {
                        {|BOL003:result = result + i|};
                    }
                    return result;
                }
            }
            """;
        const string fixedSource = """
            using System.Text;

            class C
            {
                string M(int count, string seed)
                {
                    var result = new StringBuilder(seed);
                    for (int i = 0; i < count; i++)
                    {
                        result.Append(i);
                    }
                    return result.ToString();
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer, UseStringBuilderCodeFixProvider>.CodeFixAsync(source, fixedSource);
    }

    [Fact]
    public Task Offers_no_fix_when_variable_is_reassigned_outside_the_pattern()
    {
        const string source = """
            class C
            {
                string M(string[] parts)
                {
                    string result = "";
                    foreach (var part in parts)
                    {
                        {|BOL003:result += part|};
                        if (result.Length > 100)
                        {
                            result = "";
                        }
                    }
                    return result;
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer, UseStringBuilderCodeFixProvider>.CodeFixAsync(source, source);
    }
}
