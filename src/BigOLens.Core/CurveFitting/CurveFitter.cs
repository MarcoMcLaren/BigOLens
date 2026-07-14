using MathNet.Numerics;

namespace BigOLens.Core.CurveFitting;

/// <summary>A single (input size, measured value) observation.</summary>
public sealed record DataPoint(double N, double Value);

/// <summary>One candidate curve fitted to the data: f(n) = Coefficient · g(n).</summary>
public sealed record CurveFit(ComplexityClass Class, double Coefficient, double RSquared)
{
    /// <summary>Evaluates the fitted model at n.</summary>
    public double Evaluate(double n) => Coefficient * Class.BasisFunction()(n);
}

/// <summary>All candidate fits for one measurement series, ranked best-first by R².</summary>
public sealed class ComplexityFitResult
{
    public ComplexityFitResult(IReadOnlyList<CurveFit> rankedFits)
    {
        if (rankedFits.Count == 0)
        {
            throw new ArgumentException("At least one fit is required.", nameof(rankedFits));
        }

        RankedFits = rankedFits;
    }

    public IReadOnlyList<CurveFit> RankedFits { get; }

    public CurveFit BestFit => RankedFits[0];

    /// <summary>The top fits worth showing to a human (best fit plus close runners-up).</summary>
    public IReadOnlyList<CurveFit> TopFits(int count = 3) => RankedFits.Take(count).ToArray();
}

/// <summary>
/// Fits measured (n, value) data against the candidate complexity curves using
/// least-squares regression (via MathNet.Numerics) and ranks candidates by R².
/// </summary>
public static class CurveFitter
{
    /// <summary>Minimum number of distinct input sizes required for a meaningful fit.</summary>
    public const int MinimumDataPoints = 3;

    public static ComplexityFitResult Fit(IReadOnlyList<DataPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Select(p => p.N).Distinct().Count() < MinimumDataPoints)
        {
            throw new ArgumentException(
                $"Curve fitting needs at least {MinimumDataPoints} distinct input sizes; got {points.Count}. " +
                "Add more entries to InputSizes on the [ComplexityBenchmark] attribute.",
                nameof(points));
        }

        var xs = points.Select(p => p.N).ToArray();
        var ys = points.Select(p => p.Value).ToArray();
        var maxN = xs.Max();

        var fits = new List<CurveFit>();
        foreach (var candidate in ComplexityModel.Candidates)
        {
            // 2ⁿ explodes past double range for realistic n; only consider it for tiny inputs.
            if (candidate == ComplexityClass.Exponential && maxN >= ComplexityModel.ExponentialMaxN)
            {
                continue;
            }

            var g = candidate.BasisFunction();
            var basis = xs.Select(g).ToArray();

            // A basis that is all-zero over the sampled sizes (e.g. log n when every n = 1)
            // cannot be fitted.
            if (basis.All(b => b == 0.0))
            {
                continue;
            }

            // Least-squares fit of the single-coefficient model y = c·g(n).
            var coefficient = MathNet.Numerics.Fit.LinearCombination(xs, ys, g)[0];
            if (double.IsNaN(coefficient) || double.IsInfinity(coefficient))
            {
                continue;
            }

            // Complexity coefficients are physically non-negative (time/bytes per unit work).
            // A negative c means the shape is a very poor match; clamp and let R² reflect it.
            if (coefficient < 0)
            {
                coefficient = 0;
            }

            var predicted = basis.Select(b => coefficient * b).ToArray();
            var rSquared = RSquared(predicted, ys);
            fits.Add(new CurveFit(candidate, coefficient, rSquared));
        }

        var ranked = fits
            .OrderByDescending(f => f.RSquared)
            .ThenBy(f => f.Class) // deterministic tie-break: prefer the better (smaller) class
            .ToArray();
        return new ComplexityFitResult(ranked);
    }

    private static double RSquared(IReadOnlyList<double> predicted, IReadOnlyList<double> observed)
    {
        var mean = observed.Average();
        var ssTot = observed.Sum(y => (y - mean) * (y - mean));
        var ssRes = observed.Zip(predicted, (y, f) => (y - f) * (y - f)).Sum();

        if (ssTot == 0.0)
        {
            // Perfectly flat data (common for zero-allocation memory series):
            // a perfect prediction is a perfect fit, anything else is not.
            return ssRes == 0.0 ? 1.0 : 0.0;
        }

        return 1.0 - ssRes / ssTot;
    }
}
