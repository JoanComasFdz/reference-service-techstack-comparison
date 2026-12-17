using System.Text.Json;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Writes the k6 script for one load test: <c>GET</c> the target URL in a loop, checking for <c>200</c>, and abort the
/// test when a virtual user sees as many failed requests in a row as the limit (zero never aborts).
/// </summary>
internal static class K6Script
{
    private const string Template = """
        import http from 'k6/http';
        import { check } from 'k6';
        import exec from 'k6/execution';

        let consecutiveFailures = 0;
        const maxConsecutiveFailures = {{MAX_CONSECUTIVE_FAILURES}};

        export let options = {
          duration: '{{DURATION}}',
          vus: {{VUS}},
        };

        export default function() {
          let response = http.get({{URL}});
          let success = check(response, {
            'status is 200': (r) => r.status === 200,
          });

          if (success) {
            consecutiveFailures = 0;
          } else {
            consecutiveFailures++;
            if (maxConsecutiveFailures > 0 && consecutiveFailures >= maxConsecutiveFailures) {
              exec.test.abort(`Aborting: ${consecutiveFailures} consecutive failures detected`);
            }
          }
        }

        """;

    /// <summary>
    /// The script's text. The URL is written as a JSON string literal, so a quote in it can't break the script.
    /// </summary>
    public static string Render(
        TargetUrl targetUrl,
        LoadDuration duration,
        VirtualUsers virtualUsers,
        ConsecutiveFailureLimit failureLimit)
    {
        var urlLiteral = JsonSerializer.Serialize(targetUrl.Value);
        var durationText = FormatDuration(duration);
        return Template
            .Replace("{{URL}}", urlLiteral)
            .Replace("{{DURATION}}", durationText)
            .Replace("{{VUS}}", $"{virtualUsers}")
            .Replace("{{MAX_CONSECUTIVE_FAILURES}}", $"{failureLimit}");
    }

    /// <summary>
    /// <paramref name="duration"/> as k6 reads it: whole seconds (<c>90s</c>), or milliseconds when it isn't a whole
    /// number of seconds (<c>1500ms</c>).
    /// </summary>
    public static string FormatDuration(LoadDuration duration)
    {
        var milliseconds = (long)duration.Value.TotalMilliseconds;
        return milliseconds % 1000 == 0 ? $"{milliseconds / 1000}s" : $"{milliseconds}ms";
    }
}
