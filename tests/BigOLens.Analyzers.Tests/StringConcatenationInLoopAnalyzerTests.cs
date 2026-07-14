using Xunit;

namespace BigOLens.Analyzers.Tests;

public class StringConcatenationInLoopAnalyzerTests
{
    [Fact]
    public Task Flags_add_assignment_inside_foreach()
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
        return Verify<StringConcatenationInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Flags_self_concatenation_assignment_inside_for()
    {
        const string source = """
            class C
            {
                string M(int count)
                {
                    string result = "";
                    for (int i = 0; i < count; i++)
                    {
                        {|BOL003:result = result + i|};
                    }
                    return result;
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_concatenation_outside_loop()
    {
        const string source = """
            class C
            {
                string M(string a, string b)
                {
                    string result = a;
                    result += b;
                    return result;
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_numeric_accumulation_in_loop()
    {
        const string source = """
            class C
            {
                int M(int[] values)
                {
                    int sum = 0;
                    foreach (var v in values)
                    {
                        sum += v;
                    }
                    return sum;
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer>.AnalyzerAsync(source);
    }

    [Fact]
    public Task Does_not_flag_plain_reassignment_without_self_reference()
    {
        const string source = """
            class C
            {
                string M(string[] parts)
                {
                    string last = "";
                    foreach (var part in parts)
                    {
                        last = part;
                    }
                    return last;
                }
            }
            """;
        return Verify<StringConcatenationInLoopAnalyzer>.AnalyzerAsync(source);
    }
}
