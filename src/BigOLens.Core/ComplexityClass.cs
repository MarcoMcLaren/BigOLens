namespace BigOLens.Core;

/// <summary>
/// The complexity classes BigOLens can fit against, ordered from best to worst.
/// The numeric order is meaningful: a higher value is asymptotically worse,
/// which is what the CI gate compares.
/// </summary>
public enum ComplexityClass
{
    Constant = 0,
    Logarithmic = 1,
    Linear = 2,
    Linearithmic = 3,
    Quadratic = 4,
    Cubic = 5,
    Exponential = 6,
}

public static class ComplexityModel
{
    /// <summary>All candidate classes, best to worst.</summary>
    public static readonly IReadOnlyList<ComplexityClass> Candidates =
    [
        ComplexityClass.Constant,
        ComplexityClass.Logarithmic,
        ComplexityClass.Linear,
        ComplexityClass.Linearithmic,
        ComplexityClass.Quadratic,
        ComplexityClass.Cubic,
        ComplexityClass.Exponential,
    ];

    /// <summary>
    /// O(2ⁿ) is only fitted when every measured n is below this bound; beyond it
    /// the basis function overflows double precision long before it is plausible.
    /// </summary>
    public const int ExponentialMaxN = 30;

    public static string DisplayName(this ComplexityClass complexity) => complexity switch
    {
        ComplexityClass.Constant => "O(1)",
        ComplexityClass.Logarithmic => "O(log n)",
        ComplexityClass.Linear => "O(n)",
        ComplexityClass.Linearithmic => "O(n log n)",
        ComplexityClass.Quadratic => "O(n²)",
        ComplexityClass.Cubic => "O(n³)",
        ComplexityClass.Exponential => "O(2ⁿ)",
        _ => throw new ArgumentOutOfRangeException(nameof(complexity)),
    };

    /// <summary>The basis function g(n) for the model f(n) = c·g(n).</summary>
    public static Func<double, double> BasisFunction(this ComplexityClass complexity) => complexity switch
    {
        ComplexityClass.Constant => static _ => 1.0,
        ComplexityClass.Logarithmic => static n => Math.Log(n),
        ComplexityClass.Linear => static n => n,
        ComplexityClass.Linearithmic => static n => n * Math.Log(n),
        ComplexityClass.Quadratic => static n => n * n,
        ComplexityClass.Cubic => static n => n * n * n,
        ComplexityClass.Exponential => static n => Math.Pow(2.0, n),
        _ => throw new ArgumentOutOfRangeException(nameof(complexity)),
    };

    /// <summary>
    /// Parses a human-written complexity string such as "O(n)", "O(n^2)", "O(n²)",
    /// "O(n log n)", "O(nlogn)", "O(2^n)". Case- and whitespace-insensitive; the
    /// surrounding "O(...)" is optional.
    /// </summary>
    public static bool TryParse(string? text, out ComplexityClass complexity)
    {
        complexity = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var s = text!
            .ToLowerInvariant()
            .Replace(" ", "")
            .Replace("*", "")
            .Replace("·", "");
        if (s.StartsWith("o(") && s.EndsWith(")"))
        {
            s = s.Substring(2, s.Length - 3);
        }

        switch (s)
        {
            case "1" or "c" or "constant":
                complexity = ComplexityClass.Constant;
                return true;
            case "logn" or "log(n)" or "log":
                complexity = ComplexityClass.Logarithmic;
                return true;
            case "n" or "linear":
                complexity = ComplexityClass.Linear;
                return true;
            case "nlogn" or "nlog(n)" or "linearithmic":
                complexity = ComplexityClass.Linearithmic;
                return true;
            case "n^2" or "n2" or "n²" or "quadratic":
                complexity = ComplexityClass.Quadratic;
                return true;
            case "n^3" or "n3" or "n³" or "cubic":
                complexity = ComplexityClass.Cubic;
                return true;
            case "2^n" or "2n" or "2ⁿ" or "exponential":
                complexity = ComplexityClass.Exponential;
                return true;
            default:
                return false;
        }
    }

    public static ComplexityClass Parse(string text)
    {
        if (!TryParse(text, out var complexity))
        {
            throw new FormatException(
                $"Unrecognized complexity '{text}'. Expected one of: O(1), O(log n), O(n), O(n log n), O(n^2), O(n^3), O(2^n).");
        }

        return complexity;
    }
}
