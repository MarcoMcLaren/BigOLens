using BigOLens.Core;
using BigOLens.Core.CurveFitting;
using Xunit;

namespace BigOLens.Core.Tests;

public class CurveFitterTests
{
    private static readonly int[] TypicalSizes = [100, 1_000, 10_000, 100_000, 1_000_000];

    /// <summary>Builds (n, f(n)·noise) points with deterministic multiplicative noise.</summary>
    private static List<DataPoint> Synthesize(IEnumerable<int> sizes, Func<double, double> f, double noiseFraction = 0.03)
    {
        var random = new Random(Seed: 12345);
        return sizes
            .Select(n => new DataPoint(n, f(n) * (1.0 + noiseFraction * (random.NextDouble() - 0.5))))
            .ToList();
    }

    [Fact]
    public void Fits_linear_data_as_linear()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 5.0 * n));

        Assert.Equal(ComplexityClass.Linear, result.BestFit.Class);
        Assert.True(result.BestFit.RSquared > 0.99);
        Assert.InRange(result.BestFit.Coefficient, 4.5, 5.5);
    }

    [Fact]
    public void Fits_quadratic_data_as_quadratic()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 3.0 * n * n));

        Assert.Equal(ComplexityClass.Quadratic, result.BestFit.Class);
        Assert.True(result.BestFit.RSquared > 0.99);
    }

    [Fact]
    public void Fits_constant_data_as_constant()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, _ => 42.0));

        Assert.Equal(ComplexityClass.Constant, result.BestFit.Class);
    }

    [Fact]
    public void Fits_logarithmic_data_as_logarithmic()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 7.0 * Math.Log(n)));

        Assert.Equal(ComplexityClass.Logarithmic, result.BestFit.Class);
    }

    [Fact]
    public void Fits_linearithmic_data_as_linearithmic()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 2.0 * n * Math.Log(n)));

        Assert.Equal(ComplexityClass.Linearithmic, result.BestFit.Class);
    }

    [Fact]
    public void Fits_cubic_data_as_cubic()
    {
        var result = CurveFitter.Fit(Synthesize([100, 300, 1_000, 3_000, 10_000], n => 0.5 * n * n * n));

        Assert.Equal(ComplexityClass.Cubic, result.BestFit.Class);
    }

    [Fact]
    public void Fits_exponential_data_as_exponential_when_n_is_small()
    {
        var result = CurveFitter.Fit(Synthesize([5, 10, 15, 20, 25], n => 1.5 * Math.Pow(2, n)));

        Assert.Equal(ComplexityClass.Exponential, result.BestFit.Class);
    }

    [Fact]
    public void Excludes_exponential_candidate_when_n_is_large()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 5.0 * n));

        Assert.DoesNotContain(result.RankedFits, f => f.Class == ComplexityClass.Exponential);
    }

    [Fact]
    public void Linear_data_with_constant_overhead_still_fits_linear()
    {
        // Real measurements always carry per-call overhead; it must not fool the fitter.
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 5.0 * n + 2_000.0));

        Assert.Equal(ComplexityClass.Linear, result.BestFit.Class);
    }

    [Fact]
    public void All_zero_data_fits_constant_perfectly()
    {
        // Zero-allocation methods produce an all-zero memory series.
        var points = TypicalSizes.Select(n => new DataPoint(n, 0.0)).ToList();

        var result = CurveFitter.Fit(points);

        Assert.Equal(ComplexityClass.Constant, result.BestFit.Class);
        Assert.Equal(1.0, result.BestFit.RSquared);
    }

    [Fact]
    public void Fewer_than_three_distinct_sizes_throws()
    {
        var points = new List<DataPoint> { new(10, 1.0), new(20, 2.0) };

        var ex = Assert.Throws<ArgumentException>(() => CurveFitter.Fit(points));
        Assert.Contains("InputSizes", ex.Message);
    }

    [Fact]
    public void TopFits_returns_at_most_three_ranked_by_r_squared()
    {
        var result = CurveFitter.Fit(Synthesize(TypicalSizes, n => 5.0 * n));

        var top = result.TopFits();
        Assert.InRange(top.Count, 1, 3);
        Assert.Equal(top.OrderByDescending(f => f.RSquared).Select(f => f.Class), top.Select(f => f.Class));
        Assert.Equal(result.BestFit, top[0]);
    }

    [Fact]
    public void Evaluate_reproduces_the_fitted_model()
    {
        var fit = new CurveFit(ComplexityClass.Quadratic, Coefficient: 2.0, RSquared: 1.0);

        Assert.Equal(200.0, fit.Evaluate(10.0));
    }
}
