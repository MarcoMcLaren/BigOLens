using System.Text;

namespace SampleProject;

/// <summary>
/// Deliberately suspicious code that lights up each BigOLens analyzer rule when
/// this project builds (see the BOL001–BOL005 warnings in the build output, or
/// open this file in VS / Rider / VS Code with the analyzer installed).
/// Each method also shows the fixed alternative.
/// </summary>
public static class AnalyzerShowcase
{
    // BOL001: nested loop over the same collection
    public static int CountPairs(List<int> items)
    {
        var pairs = 0;
        foreach (var a in items)
        {
            foreach (var b in items) // BOL001 fires here
            {
                if (a + b == 10)
                {
                    pairs++;
                }
            }
        }

        return pairs;
    }

    // BOL002: O(n) lookup in a loop (List.Contains) — the code fix offers HashSet<T>
    public static bool HasDuplicates(int[] ids)
    {
        var seen = new List<int>();
        foreach (var id in ids)
        {
            if (seen.Contains(id)) // BOL002 fires here
            {
                return true;
            }

            seen.Add(id);
        }

        return false;
    }

    // BOL003: string concatenation in a loop — the code fix rewrites to StringBuilder
    public static string JoinSlow(string[] parts)
    {
        var result = "";
        foreach (var part in parts)
        {
            result += part; // BOL003 fires here
        }

        return result;
    }

    public static string JoinFast(string[] parts)
    {
        var result = new StringBuilder();
        foreach (var part in parts)
        {
            result.Append(part);
        }

        return result.ToString();
    }

    // BOL004: multiple recursion without memoization (naive Fibonacci)
    public static long FibNaive(int n) => n <= 1 ? n : FibNaive(n - 1) + FibNaive(n - 2); // BOL004 fires here

    public static long FibFast(int n)
    {
        long previous = 0, current = 1;
        for (var i = 0; i < n; i++)
        {
            (previous, current) = (current, previous + current);
        }

        return previous;
    }

    // BOL005: triple-nested loop
    public static int CountTriples(int[] values)
    {
        var count = 0;
        for (var i = 0; i < values.Length; i++)
        {
            for (var j = 0; j < values.Length; j++)
            {
                for (var k = 0; k < values.Length; k++) // BOL005 fires here
                {
                    if (values[i] + values[j] + values[k] == 0)
                    {
                        count++;
                    }
                }
            }
        }

        return count;
    }
}
