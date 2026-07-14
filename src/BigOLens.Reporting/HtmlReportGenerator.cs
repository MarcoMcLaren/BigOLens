using System.Reflection;
using System.Text;
using System.Text.Json;
using BigOLens.Core;
using BigOLens.Core.CurveFitting;

namespace BigOLens.Reporting;

/// <summary>
/// Renders a ComplexityRunReport as a single self-contained HTML file: Chart.js is
/// embedded inline (no CDN, no network), one time chart and one memory chart per
/// method with the best-fit curve overlaid, plus the raw data table.
/// </summary>
public static class HtmlReportGenerator
{
    private const int FitCurveSamples = 60;

    public static void WriteToFile(ComplexityRunReport report, string path)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, Generate(report), Encoding.UTF8);
    }

    public static string Generate(ComplexityRunReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        // User-controlled strings in the payload are HTML-encoded up front because the
        // render script injects them via innerHTML; relaxed JSON escaping keeps the
        // encoded entities intact.
        var payload = JsonSerializer.Serialize(
            BuildPayload(report),
            new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        var chartJs = LoadEmbeddedChartJs();

        var html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"en\">");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"utf-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.AppendLine($"<title>BigOLens report — {Escape(report.AssemblyName)}</title>");
        html.AppendLine("<style>");
        html.AppendLine(Css);
        html.AppendLine("</style>");
        html.AppendLine("<script>");
        html.AppendLine(chartJs);
        html.AppendLine("</script>");
        html.AppendLine("</head>");
        html.AppendLine("<body>");
        html.AppendLine("<header>");
        html.AppendLine("<h1>BigOLens complexity report</h1>");
        html.AppendLine($"<p class=\"meta\">Assembly <strong>{Escape(report.AssemblyName)}</strong> · {report.Timestamp:yyyy-MM-dd HH:mm} UTC · {report.Methods.Count} method(s) measured</p>");
        html.AppendLine("</header>");
        html.AppendLine("<main id=\"report\"></main>");

        if (report.Skipped.Count > 0)
        {
            html.AppendLine("<section class=\"skipped\">");
            html.AppendLine("<h2>Skipped benchmarks</h2>");
            html.AppendLine("<ul>");
            foreach (var skip in report.Skipped)
            {
                html.AppendLine($"<li><code>{Escape(skip.MethodId)}</code> — {Escape(skip.Reason)}</li>");
            }

            html.AppendLine("</ul>");
            html.AppendLine("</section>");
        }

        html.AppendLine("<script>");
        html.AppendLine($"const DATA = {payload};");
        html.AppendLine(RenderScript);
        html.AppendLine("</script>");
        html.AppendLine("</body>");
        html.AppendLine("</html>");
        return html.ToString();
    }

    private static object BuildPayload(ComplexityRunReport report)
    {
        return new
        {
            methods = report.Methods.Select(m => new
            {
                id = Escape(m.MethodId),
                name = Escape(m.DisplayName),
                expected = m.Expected?.DisplayName(),
                verdict = m.Verdict.ToString(),
                time = BuildSeries(m, m.TimeFits, m.Measurements.Select(x => ((double)x.N, x.MeanNanoseconds))),
                memory = BuildSeries(m, m.MemoryFits, m.Measurements.Select(x => ((double)x.N, x.AllocatedBytes))),
                rows = m.Measurements.Select(x => new { n = x.N, ns = x.MeanNanoseconds, bytes = x.AllocatedBytes }),
            }),
        };
    }

    private static object BuildSeries(
        MethodComplexityReport method,
        ComplexityFitResult fits,
        IEnumerable<(double N, double Value)> points)
    {
        var pointList = points.ToArray();
        return new
        {
            best = fits.BestFit.Class.DisplayName(),
            top = fits.TopFits().Select(f => new { label = f.Class.DisplayName(), r2 = f.RSquared }),
            points = pointList.Select(p => new { x = p.N, y = p.Value }),
            fit = SampleFitCurve(fits.BestFit, pointList),
        };
    }

    private static IEnumerable<object> SampleFitCurve(CurveFit fit, IReadOnlyList<(double N, double Value)> points)
    {
        var minN = points.Min(p => p.N);
        var maxN = points.Max(p => p.N);
        if (minN <= 0 || maxN <= minN)
        {
            return points.Select(p => (object)new { x = p.N, y = fit.Evaluate(p.N) });
        }

        // Geometric spacing so the curve looks smooth on a logarithmic x axis.
        var ratio = Math.Pow(maxN / minN, 1.0 / (FitCurveSamples - 1));
        var samples = new List<object>(FitCurveSamples);
        for (var i = 0; i < FitCurveSamples; i++)
        {
            var n = minN * Math.Pow(ratio, i);
            samples.Add(new { x = n, y = fit.Evaluate(n) });
        }

        return samples;
    }

    private static string LoadEmbeddedChartJs()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("BigOLens.Reporting.chart.umd.min.js")
            ?? throw new InvalidOperationException("Embedded Chart.js resource not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string Escape(string text) => System.Net.WebUtility.HtmlEncode(text);

    private const string Css = """
        :root { color-scheme: light; }
        * { box-sizing: border-box; }
        body { font-family: 'Segoe UI', system-ui, sans-serif; margin: 0; background: #f5f6f8; color: #1c2331; }
        header { background: #1c2331; color: #fff; padding: 24px 32px; }
        header h1 { margin: 0 0 4px; font-size: 22px; }
        header .meta { margin: 0; opacity: 0.75; font-size: 13px; }
        main { padding: 24px 32px; max-width: 1100px; margin: 0 auto; }
        section.method { background: #fff; border-radius: 10px; box-shadow: 0 1px 4px rgba(0,0,0,.08); padding: 20px 24px; margin-bottom: 28px; }
        section.method h2 { margin: 0 0 2px; font-size: 18px; }
        section.method .id { color: #667; font-size: 12px; font-family: Consolas, monospace; }
        .badges { margin: 10px 0 16px; }
        .badge { display: inline-block; border-radius: 20px; padding: 3px 12px; font-size: 12px; font-weight: 600; margin-right: 8px; }
        .badge.time { background: #e3edff; color: #1b4dbf; }
        .badge.mem { background: #e7f7ec; color: #187a3c; }
        .badge.pass { background: #d9f2df; color: #14692f; }
        .badge.fail { background: #fde3e3; color: #b3261e; }
        .charts { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; }
        @media (max-width: 900px) { .charts { grid-template-columns: 1fr; } }
        .chart-box { position: relative; height: 300px; }
        .fits { font-size: 12px; color: #556; margin: 6px 0 0; }
        table { border-collapse: collapse; margin-top: 16px; font-size: 13px; width: 100%; }
        th, td { border: 1px solid #e2e5ea; padding: 5px 10px; text-align: right; }
        th { background: #f0f2f5; }
        td:first-child, th:first-child { text-align: left; }
        section.skipped { max-width: 1100px; margin: 0 auto 40px; padding: 0 32px; font-size: 13px; color: #556; }
        """;

    private const string RenderScript = """
        function fmtTime(ns) {
          if (ns >= 1e9) return (ns / 1e9).toFixed(2) + ' s';
          if (ns >= 1e6) return (ns / 1e6).toFixed(2) + ' ms';
          if (ns >= 1e3) return (ns / 1e3).toFixed(2) + ' µs';
          return ns.toFixed(1) + ' ns';
        }
        function fmtBytes(b) {
          if (b >= 1 << 30) return (b / (1 << 30)).toFixed(2) + ' GB';
          if (b >= 1 << 20) return (b / (1 << 20)).toFixed(2) + ' MB';
          if (b >= 1 << 10) return (b / (1 << 10)).toFixed(2) + ' KB';
          return b.toFixed(0) + ' B';
        }
        function makeChart(canvas, series, yTitle, fmt) {
          const logY = series.points.every(p => p.y > 0);
          new Chart(canvas, {
            data: {
              datasets: [
                {
                  type: 'scatter', label: 'measured', data: series.points,
                  backgroundColor: '#1b4dbf', pointRadius: 5,
                },
                {
                  type: 'line', label: 'best fit: ' + series.best, data: series.fit,
                  borderColor: '#e8871e', borderWidth: 2, pointRadius: 0, fill: false, tension: 0,
                },
              ],
            },
            options: {
              responsive: true, maintainAspectRatio: false, animation: false,
              scales: {
                x: { type: 'logarithmic', title: { display: true, text: 'input size n' } },
                y: { type: logY ? 'logarithmic' : 'linear', title: { display: true, text: yTitle } },
              },
              plugins: {
                tooltip: { callbacks: { label: ctx => 'n=' + ctx.parsed.x.toLocaleString() + ' → ' + fmt(ctx.parsed.y) } },
              },
            },
          });
        }
        function fitsLine(series) {
          return 'Candidates: ' + series.top.map(f => `${f.label} (R²=${f.r2.toFixed(4)})`).join(' · ');
        }
        const main = document.getElementById('report');
        DATA.methods.forEach((m, i) => {
          const section = document.createElement('section');
          section.className = 'method';
          const verdictBadge =
            m.verdict === 'Pass' ? `<span class="badge pass">expected ${m.expected} ✓</span>` :
            m.verdict === 'Fail' ? `<span class="badge fail">expected ${m.expected} ✗ measured ${m.time.best}</span>` : '';
          section.innerHTML = `
            <h2>${m.name}</h2>
            <div class="id">${m.id}</div>
            <div class="badges">
              <span class="badge time">time ${m.time.best}</span>
              <span class="badge mem">memory ${m.memory.best}</span>
              ${verdictBadge}
            </div>
            <div class="charts">
              <div>
                <div class="chart-box"><canvas id="time-${i}"></canvas></div>
                <p class="fits">${fitsLine(m.time)}</p>
              </div>
              <div>
                <div class="chart-box"><canvas id="mem-${i}"></canvas></div>
                <p class="fits">${fitsLine(m.memory)}</p>
              </div>
            </div>
            <table>
              <thead><tr><th>n</th><th>mean time</th><th>allocated</th></tr></thead>
              <tbody>
                ${m.rows.map(r => `<tr><td>${r.n.toLocaleString()}</td><td>${fmtTime(r.ns)}</td><td>${fmtBytes(r.bytes)}</td></tr>`).join('')}
              </tbody>
            </table>`;
          main.appendChild(section);
          makeChart(section.querySelector(`#time-${i}`), m.time, 'mean time (ns)', fmtTime);
          makeChart(section.querySelector(`#mem-${i}`), m.memory, 'allocated (bytes)', fmtBytes);
        });
        """;
}
