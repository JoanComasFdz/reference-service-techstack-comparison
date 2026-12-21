using System.Text.Json;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Writes the k6 script for one load test: send the request in a loop, checking the answer, and abort the test when a
/// virtual user sees as many failed requests in a row as the limit (zero never aborts). A read <c>GET</c>s the URL and
/// expects <c>200</c>; a write <c>POST</c>s a new <c>instrument.status.changed</c> CloudEvent and expects <c>201</c>
/// with the stored row's numeric <c>id</c>.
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

        export let options = {
          duration: '{{DURATION}}',
          vus: {{VUS}},
          // Only the tag the load test reads on the points k6 streams to the tester: whether the request succeeded. The
          // others made up half the bytes.
          systemTags: ['expected_response'],
        };
        {{REQUEST}}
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

    private const string ReadRequest = """

        // Only 200 counts as a success in expected_response, as in the check.
        http.setResponseCallback(http.expectedStatuses(200));

        function send() {
          let response = http.get(url);
          return check(response, {
            'status is 200': (r) => r.status === 200,
          });
        }

        """;

    // The event has the shape the tester publishes to RabbitMQ: the services parse both with the same code. Its id is
    // unique in the test (virtual user and iteration). Device and transition cycle with the iteration, from the same
    // lists the publisher picks from at random.
    private const string WriteRequest = """

        // Only 201 counts as a success in expected_response, as in the check.
        http.setResponseCallback(http.expectedStatuses(201));

        const params = { headers: { 'Content-Type': 'application/json' } };
        const transitions = [
          ['IDLE', 'RUNNING'],
          ['RUNNING', 'IDLE'],
          ['IDLE', 'ERROR'],
          ['ERROR', 'IDLE'],
          ['RUNNING', 'ERROR'],
          ['ERROR', 'RUNNING'],
        ];

        function statusChangedEvent() {
          const iteration = exec.scenario.iterationInTest;
          const transition = transitions[iteration % transitions.length];
          const device = String(iteration % 999 + 1).padStart(3, '0');
          const now = new Date().toISOString();
          return JSON.stringify({
            specversion: '1.0',
            id: `${exec.vu.idInTest}-${exec.vu.iterationInScenario}`,
            source: 'urn:uuid:dotnet-performance-tester',
            type: 'instrument.status.changed',
            time: now,
            datacontenttype: 'application/json',
            dataschema: 'https://github.com/jcomasfz/performance-tester/schemas/instrument-status-changed-v1.json',
            data: {
              deviceId: `DEVICE-${device}`,
              previousStatus: transition[0],
              currentStatus: transition[1],
              timestamp: now,
            },
          });
        }

        function hasId(response) {
          try {
            return Number.isInteger(response.json('id'));
          } catch (e) {
            return false;
          }
        }

        function send() {
          let response = http.post(url, statusChangedEvent(), params);
          return check(response, {
            'status is 201': (r) => r.status === 201,
            'body has the id': (r) => hasId(r),
          });
        }

        """;

    /// <summary>
    /// The script's text. The URL is written as a JSON string literal, so a quote in it can't break the script.
    /// </summary>
    public static string Render(
        LoadRequest request,
        LoadDuration duration,
        VirtualUsers virtualUsers,
        ConsecutiveFailureLimit failureLimit)
    {
        var urlLiteral = JsonSerializer.Serialize(request.Target.Value);
        var durationText = FormatDuration(duration);
        var send = request.Match(read => ReadRequest, write => WriteRequest);
        return Template
            .Replace("{{REQUEST}}", send)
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
