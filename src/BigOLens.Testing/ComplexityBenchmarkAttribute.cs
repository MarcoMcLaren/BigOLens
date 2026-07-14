using System;

namespace BigOLens.Testing
{
    /// <summary>
    /// Marks a method for empirical Big O complexity measurement by the
    /// <c>bigolens</c> CLI tool. The method is executed at each input size in
    /// <see cref="InputSizes"/>; time and allocated memory are measured and
    /// fitted against known complexity curves.
    /// </summary>
    /// <remarks>
    /// If the method takes parameters, a companion static method marked with
    /// <see cref="ComplexityGeneratorAttribute"/> must produce them for a given n.
    /// Async methods are not supported in v1 and are skipped with a message.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class ComplexityBenchmarkAttribute : Attribute
    {
        /// <summary>
        /// The input sizes (n) to measure at. More sizes across a wider range give
        /// a more trustworthy fit; at least three distinct sizes are required.
        /// </summary>
        public int[] InputSizes { get; set; } = new[] { 100, 1_000, 10_000, 100_000 };

        /// <summary>
        /// Optional expected time complexity, e.g. "O(n)" or "O(n log n)".
        /// When set, <c>bigolens run</c> exits non-zero if the measured time
        /// complexity is worse — usable as a CI gate against complexity regressions.
        /// </summary>
        public string? Expected { get; set; }

        /// <summary>Optional friendly name for reports; defaults to the method name.</summary>
        public string? DisplayName { get; set; }
    }

    /// <summary>
    /// Marks a static method that generates the argument list for a
    /// <see cref="ComplexityBenchmarkAttribute"/> method at a given input size.
    /// Signature: <c>static object[] Generate(int n)</c>. Generation runs during
    /// setup and is not included in the measurement.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class ComplexityGeneratorAttribute : Attribute
    {
        public ComplexityGeneratorAttribute(string targetMethodName)
        {
            TargetMethodName = targetMethodName ?? throw new ArgumentNullException(nameof(targetMethodName));
        }

        /// <summary>The name of the benchmark method this generator feeds (use nameof).</summary>
        public string TargetMethodName { get; }
    }
}
