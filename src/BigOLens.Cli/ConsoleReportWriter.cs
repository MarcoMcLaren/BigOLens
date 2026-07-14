using System.Text;
using BigOLens.Core;

namespace BigOLens.Cli;

/// <summary>Formats the run report as a console summary table.</summary>
public static class ConsoleReportWriter
{
    public static string Format(ComplexityRunReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine($"BigOLens results for {report.AssemblyName} ({report.Methods.Count} method(s))");
        sb.AppendLine();

        if (report.Methods.Count > 0)
        {
            var rows = new List<string[]>
            {
                new[] { "Method", "Time", "R²", "Memory", "R²", "Expected", "Verdict" },
            };
            rows.AddRange(report.Methods.Select(m => new[]
            {
                m.DisplayName,
                m.TimeFits.BestFit.Class.DisplayName(),
                m.TimeFits.BestFit.RSquared.ToString("F4"),
                m.MemoryFits.BestFit.Class.DisplayName(),
                m.MemoryFits.BestFit.RSquared.ToString("F4"),
                m.Expected?.DisplayName() ?? "—",
                m.Verdict switch
                {
                    ExpectationVerdict.Pass => "PASS",
                    ExpectationVerdict.Fail => "FAIL",
                    _ => "—",
                },
            }));

            var widths = Enumerable.Range(0, rows[0].Length)
                .Select(col => rows.Max(r => r[col].Length))
                .ToArray();

            AppendRow(sb, rows[0], widths);
            sb.AppendLine(string.Join("-+-", widths.Select(w => new string('-', w))));
            foreach (var row in rows.Skip(1))
            {
                AppendRow(sb, row, widths);
            }

            sb.AppendLine();
            foreach (var method in report.Methods)
            {
                var candidates = string.Join("  ", method.TimeFits.TopFits()
                    .Select(f => $"{f.Class.DisplayName()} (R²={f.RSquared:F4})"));
                sb.AppendLine($"  {method.DisplayName}: time candidates {candidates}");
            }
        }
        else
        {
            sb.AppendLine("No benchmarks were measured.");
        }

        if (report.Skipped.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Skipped:");
            foreach (var skip in report.Skipped)
            {
                sb.AppendLine($"  {skip.MethodId}: {skip.Reason}");
            }
        }

        return sb.ToString();
    }

    private static void AppendRow(StringBuilder sb, string[] cells, int[] widths)
    {
        sb.AppendLine(string.Join(" | ", cells.Select((c, i) => c.PadRight(widths[i]))));
    }
}
