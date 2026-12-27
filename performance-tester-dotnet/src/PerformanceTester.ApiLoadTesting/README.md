# PerformanceTester.ApiLoadTesting

Loads the service's API with [k6](https://grafana.com/docs/k6/latest/) for a set duration, and measures how many requests were made, how many failed, and how long the successful ones took and how fast they went. Failed requests are counted, but left out of the throughput and response times (goodput): a 500 or 404 is the cheapest answer a server can give.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/ApiLoadTesting/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of ApiLoadTesting, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/ApiLoadTesting/) of a run, the output reader, the summary and the k6 exit codes. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddApiLoadTesting();
var tester = host.Services.GetRequiredService<ApiLoadTester>();

var run = await tester.RunAsync(
    request,                                // new LoadRequest.Read(TargetUrl.Parse("http://localhost:8094/kpi"))
                                            // or new LoadRequest.Write(… "/instrument-status")
    duration,                               // LoadDuration.Parse(TimeSpan.FromSeconds(30))
    virtualUsers,                           // VirtualUsers.Parse(1)
    failureLimit,                           // ConsecutiveFailureLimit.Parse(3); 0 never aborts
    ApiLoadTester.DefaultScriptDirectory,   // or a folder of your own
    progress => { /* ApiLoadTesterProgress */ },
    ct);
// Result<ApiLoadTestResult, string>
```

The result is a success whether k6 ran for the whole duration or a virtual user aborted it: `result.Outcome` is `Completed` or `Aborted(reason)`, and the metrics cover the requests made until then. It is a failure when k6 couldn't be found, the script couldn't be written, or k6 exited with another code. Cancelling `ct` kills k6, then throws `OperationCanceledException`.

k6 must be installed: on the `PATH`, in `~/.local/bin` or in `/usr/local/bin` (`sudo snap install k6`, `brew install k6`, `choco install k6`). The script goes to `~/.cache/performance-tester/k6` by default, not `/tmp`, which k6 installed as a snap can't read; it is deleted after the run.

## A run

A forward-only railway: find k6 (`k6 version`) → write the script → run `k6 run --quiet --summary-mode=disabled --out json=- script.js` → interpret the exit code → summarise. Any step that fails ends the run with its reason.

- **The script** (`K6Script`): k6 writes one tag on its points (`systemTags: ['expected_response']`), whether the request's status was the expected one: the summary reads no other, and they made up half the bytes it streams. Each virtual user sends the request in a loop and checks the answer. A `Read` `GET`s the URL and expects `200`; only `200` counts as a success in `expected_response`. A `Write` `POST`s a new `instrument.status.changed` CloudEvent, in the shape the tester publishes to RabbitMQ (an id unique in the test, devices and transitions cycling like the publisher's), and expects `201` with a numeric `id` in the body; only `201` counts as a success in `expected_response`. After as many failed requests in a row as the limit, it calls `exec.test.abort`, and k6 exits with code 108.
- **Reading k6's output** (`OutputReader`): k6 writes one JSON line per measurement, 14 per request. A point's line starts with its metric's name, so `K6OutputLines` reads k6's output as bytes and drops the points of the metrics the summary doesn't use by their first bytes (`K6Output.IsUnusedPoint`), before they become strings or their JSON is parsed: parsing every line cost the tester about a third of a core, taken from the machine the service runs on, and making a string of every line about 65 MB of garbage a second at 6,000 requests a second (16 MB with the drop). Each line goes through `OutputReader.Decide`, which keeps the three metrics the summary needs (`http_reqs` and `http_req_duration`, each with its `expected_response` tag, and `vus`), counts the requests and failures, and reports progress at most every 500 ms. `--quiet` and `--summary-mode=disabled` keep k6's banner, progress line and end-of-test summary off stdout: sharing the stream with the data, the progress line cut a JSON line about once a second, losing its point (a request among them, now and then). A line that should have been read but wasn't (not JSON, or a point without a time or a number) is counted in `UnreadableLines` on the result, logged at debug level, and the count logged as a warning at the end: the run still succeeds, since a lost line moves the figures by less than their margin, and the report records the count (`unreadable_k6_lines` in the API results). It is zero in a sound run.
- **The exit code** (`K6Exit`): `0` completed, `108` aborted (the reason is read from k6's error output), anything else is a failure with the end of k6's error output.
- **The summary** (`LoadTestSummary`): request counts, all and failed; average, 95th and 99th percentile response times of the successful requests (nearest rank), and each percentile's 95 % margin (`P95MarginMs`, `P99MarginMs`: the larger distance to an end of its distribution-free interval, the order statistics at ranks n·p ∓ 1.96·√(n·p·(1 − p)), at least 0.01 ms; none when there are too few requests to bound it, about 400 for the 99th); the duration from the first request to the last, by the times k6 gave them, and the successful requests per second over it (the successful requests after the first over that time), so k6's start-up and shutdown are left out; and a throughput sample each time k6 counts its virtual users (once a second), with the successful requests k6 timed at or before it (by time, not by where k6 wrote them: it writes its points in batches), whose rate is the requests since the previous sample (the first request, for the first) over the time between them.

k6's usage report to Grafana is turned off (`K6_NO_USAGE_REPORT`). Its error output, a warning per failed request, is logged at debug level.

## Progress

`ApiLoadTesterProgress` is a Dunet union: `TestStarted` (duration), `RequestsCounted` (elapsed, duration, requests, failed; at most every 500 ms) and `TestFinished` (requests, failed; last, unless the run is cancelled).

## Structure

| Path | Role |
|---|---|
| `ApiLoadTester.cs` | Shell: finds k6, writes the script, runs k6 and reads its output line by line through `OutputReader.Decide`, carries out the actions, kills k6 when the run ends early. |
| `ApiLoadTesterLogs.cs` | The log events of `ApiLoadTester`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `LoadRequest.cs` | Public data: what to send (union: `Read` or `Write`, each with its URL). |
| `ApiLoadTestResult.cs`, `ApiThroughputSample.cs`, `ApiLoadTestOutcome.cs`, `ApiLoadTesterProgress.cs` | Public data: the result, its samples, how the run ended (union), and the progress events (union). |
| `ApiWarmup.cs` | Shell: the unmeasured warmup before the tests. `CallAsync(request, count, ct)` sends a `LoadRequest` `count` times, one call at a time, with one `HttpClient` (no k6): `GET` for a read, `POST` of one fixed `instrument.status.changed` event for a write. Each call waits up to 2 s (`CallTimeout`). A failed or timed-out call is logged and counted (it returns how many failed), never thrown; but after 10 calls in a row got no answer (`MaxUnansweredInARow`: a connection error or a timeout, not an error status), the batch stops and returns a failure, so a hung service fails the warmup in about 20 s. Cancelling `ct` throws. |
| `ServiceCollectionExtensions.cs` | `AddApiLoadTesting()`: registers `ApiLoadTester` and `ApiWarmup` as singletons. |
| `K6/` | Pure: `K6Script` (the script), `K6Output` (a JSON line into a `K6Point` or a `ParseLineError`; `IsUnusedPoint` on a line's bytes), `K6Exit` (the exit code and the abort reason). `K6Point` and `ParseLineError` are unions. Shell: `K6OutputLines` reads k6's output as bytes and gives back as strings the lines `K6Output.IsUnusedPoint` doesn't drop. |
| `Reading/` | The output reader: `OutputReader` (pure: `Decide` for one line), `ReadingState`, `ReadingStep`, `ReadingAction` (union: keep a point, report progress, log an unreadable line). |
| `Summary/` | `LoadTestSummary` (pure: the points into the result). |
| `ValueObjects/` | `TargetUrl`, `LoadDuration`, `VirtualUsers`, `ConsecutiveFailureLimit`, `RequestCount`, `LineCount`, and the measured `RequestsPerSecond`, `ResponseTimeMs`, `ActiveVirtualUsers`. |

The pure code is unit-tested in `PerformanceTester.ApiLoadTesting.Tests`. Integration tests (`PerformanceTester.ApiLoadTesting.IntegrationTests`) run the real k6, and `ApiWarmup`, against a local Kestrel server.
