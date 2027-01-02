using System.Globalization;
using System.Text.Json;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Writes the k6 script for one load test: make the call in a loop, checking the answer, and abort the test when a
/// virtual user sees as many failed requests in a row as the limit (zero never aborts). The call is the
/// <see cref="ApiCall"/>'s method and URL, with its body rendered for each call; it succeeds when it answers with the
/// expected status and, when the call names one, a whole number in its integer field.
/// </summary>
internal static class K6Script
{
    private const string Template = """
        import http from 'k6/http';
        import { check } from 'k6';
        import exec from 'k6/execution';

        let consecutiveFailures = 0;
        const maxConsecutiveFailures = {{MAX_CONSECUTIVE_FAILURES}};
        const url = {{URL}};
        const method = {{METHOD}};
        const expectedStatus = {{STATUS}};
        const integerField = {{INTEGER_FIELD}};
        const bodyParts = {{BODY_PARTS}};

        export let options = {
          duration: '{{DURATION}}',
          vus: {{VUS}},
          // Only the tag the load test reads on the points k6 streams to the tester: whether the request succeeded. The
          // others made up half the bytes.
          systemTags: ['expected_response'],
        };

        // Only the expected status counts as a success in expected_response, as in the check.
        http.setResponseCallback(http.expectedStatuses(expectedStatus));

        const params = { headers: { 'Content-Type': 'application/json' } };

        // The body template's parts, filled in as PayloadTemplate.Render fills them in the tester: the sequence is the
        // call's number in the test, the id is unique in the test (virtual user and iteration), now is the time.
        function renderBody() {
          const sequence = exec.scenario.iterationInTest;
          const id = `${exec.vu.idInTest}-${exec.vu.iterationInScenario}`;
          const now = new Date().toISOString();
          return bodyParts.map((part) => {
            switch (part.kind) {
              case 'text': return part.value;
              case 'id': return id;
              case 'seq': return String(sequence);
              case 'now': return now;
              case 'pick': return part.values[sequence % part.values.length];
              case 'cycle': return String(sequence % part.count + 1).padStart(String(part.count).length, '0');
            }
          }).join('');
        }

        function hasInteger(response) {
          try {
            return Number.isInteger(response.json(integerField));
          } catch (e) {
            return false;
          }
        }

        const checks = { [`status is ${expectedStatus}`]: (r) => r.status === expectedStatus };
        if (integerField !== null) {
          checks[`body has the ${integerField}`] = (r) => hasInteger(r);
        }

        function send() {
          let response = bodyParts === null
            ? http.request(method, url, null)
            : http.request(method, url, renderBody(), params);
          return check(response, checks);
        }

        export default function() {
          let success = send();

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
    /// The script's text. Every value from the call is written as a JSON literal, so a quote in it can't break the
    /// script.
    /// </summary>
    public static string Render(
        LoadRequest request,
        LoadDuration duration,
        VirtualUsers virtualUsers,
        ConsecutiveFailureLimit failureLimit)
    {
        var call = request.ToApiCall();
        var urlLiteral = JsonSerializer.Serialize(call.Url.Value);
        var methodLiteral = JsonSerializer.Serialize(call.Method.Method);
        var integerField = call.IntegerField.Match(some => JsonSerializer.Serialize(some.Value.Value), none => "null");
        var bodyParts = call.Body.Match(some => WriteParts(some.Value), none => "null");
        var durationText = FormatDuration(duration);
        return Template
            .Replace("{{URL}}", urlLiteral)
            .Replace("{{METHOD}}", methodLiteral)
            .Replace("{{STATUS}}", $"{call.Status}")
            .Replace("{{INTEGER_FIELD}}", integerField)
            .Replace("{{BODY_PARTS}}", bodyParts)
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

    /// <summary>The template's parts as a JavaScript array, one object per part, for <c>renderBody</c>.</summary>
    private static string WriteParts(PayloadTemplate template)
    {
        var parts = template.Parts.Select(WritePart);
        var joined = string.Join(", ", parts);
        return $"[{joined}]";
    }

    private static string WritePart(TemplatePart part) => part.Match(
        text => $"{{ kind: 'text', value: {JsonSerializer.Serialize(text.Value)} }}",
        id => "{ kind: 'id' }",
        sequence => "{ kind: 'seq' }",
        now => "{ kind: 'now' }",
        pick => WritePick(pick),
        cycle => $"{{ kind: 'cycle', count: {cycle.Count.ToString(CultureInfo.InvariantCulture)} }}");

    private static string WritePick(TemplatePart.Pick pick)
    {
        var values = pick.Values.Select(value => JsonSerializer.Serialize(value));
        var joined = string.Join(", ", values);
        return $"{{ kind: 'pick', values: [{joined}] }}";
    }
}
