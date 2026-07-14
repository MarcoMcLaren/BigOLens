using BigOLens.Core;
using Xunit;

namespace BigOLens.Core.Tests;

public class ComplexityModelTests
{
    [Theory]
    [InlineData("O(1)", ComplexityClass.Constant)]
    [InlineData("O(log n)", ComplexityClass.Logarithmic)]
    [InlineData("O(logn)", ComplexityClass.Logarithmic)]
    [InlineData("O(n)", ComplexityClass.Linear)]
    [InlineData("o(N)", ComplexityClass.Linear)]
    [InlineData("O(n log n)", ComplexityClass.Linearithmic)]
    [InlineData("O(nlogn)", ComplexityClass.Linearithmic)]
    [InlineData("O(n^2)", ComplexityClass.Quadratic)]
    [InlineData("O(n²)", ComplexityClass.Quadratic)]
    [InlineData("O(n2)", ComplexityClass.Quadratic)]
    [InlineData("O(n^3)", ComplexityClass.Cubic)]
    [InlineData("O(n³)", ComplexityClass.Cubic)]
    [InlineData("O(2^n)", ComplexityClass.Exponential)]
    [InlineData("O(2ⁿ)", ComplexityClass.Exponential)]
    [InlineData("n^2", ComplexityClass.Quadratic)]
    public void Parses_common_spellings(string text, ComplexityClass expected)
    {
        Assert.True(ComplexityModel.TryParse(text, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("O(n!)")]
    [InlineData("fast")]
    public void Rejects_unknown_spellings(string? text)
    {
        Assert.False(ComplexityModel.TryParse(text, out _));
    }

    [Fact]
    public void Parse_throws_with_helpful_message_for_unknown_text()
    {
        var ex = Assert.Throws<FormatException>(() => ComplexityModel.Parse("O(n!)"));
        Assert.Contains("O(n log n)", ex.Message);
    }

    [Fact]
    public void Classes_are_ordered_from_best_to_worst()
    {
        Assert.True(ComplexityClass.Constant < ComplexityClass.Logarithmic);
        Assert.True(ComplexityClass.Logarithmic < ComplexityClass.Linear);
        Assert.True(ComplexityClass.Linear < ComplexityClass.Linearithmic);
        Assert.True(ComplexityClass.Linearithmic < ComplexityClass.Quadratic);
        Assert.True(ComplexityClass.Quadratic < ComplexityClass.Cubic);
        Assert.True(ComplexityClass.Cubic < ComplexityClass.Exponential);
    }

    [Fact]
    public void Every_candidate_has_a_display_name_and_basis_function()
    {
        foreach (var candidate in ComplexityModel.Candidates)
        {
            Assert.StartsWith("O(", candidate.DisplayName());
            Assert.True(candidate.BasisFunction()(16.0) > 0.0);
        }
    }
}
