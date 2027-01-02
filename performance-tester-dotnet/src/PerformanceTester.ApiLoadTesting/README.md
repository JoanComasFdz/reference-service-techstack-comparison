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
    request,                                // new LoadRequest.Read(call) or new LoadRequest.Write(call), where call is
                                            // new ApiCall(HttpMethod.Get, url, body, expectedStatus, integerField)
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

A forward-only railway: find k6 (`k6 version`), write the script, run `k6 run --quiet --summary-mode=disabled --out json=- script.js`, interpret the exit code, summarise. The first step that fails ends the run with its reason.

- **The script** (`K6Script`): each virtual user makes the `ApiCall` in a loop: its method and URL, with its body (a `PayloadTemplate` from Infrastructure) rendered for each call, in JavaScript, as the tester renders it (`{{seq}}` is the call's number in the test, `{{id}}` the virtual user and its iteration, `{{now}}` the time). It expects the call's status and, when the call names an integer field (the reference services' write names `id`), a whole number in that field of the answer. For the reference services, the read `GET`s `/kpi` expecting `200`, and the write `POST`s an `instrument.status.changed` CloudEvent to `/instrument-status` expecting `201`. Only the expected status counts as a success (k6's `expected_response` tag, the one tag it writes). After the failure limit of failed requests in a row it aborts, and k6 exits with 108.
- **Reading k6's output** (`K6OutputLines`, `OutputReader`): one JSON line per measurement. The points the summary doesn't use are dropped by their first bytes, before they become strings: parsing every line cost about a third of a core on the machine the service runs on. A line that should have been read but wasn't is counted (`unreadable_k6_lines` in the report) and logged; the run still succeeds.
- **The exit code** (`K6Exit`): `0` completed, `108` aborted (with the reason from k6's error output), anything else a failure.
- **The summary** (`LoadTestSummary`): the requests, all and failed; average, P95 and P99 response times of the successful requests, with each percentile's 95 % margin (from the order statistics; none with too few requests); the successful requests per second from the first request to the last, so k6's start-up and shutdown are left out; and a throughput sample each second.

## Progress

`ApiLoadTesterProgress` is a Dunet union: `TestStarted` (duration), `RequestsCounted` (elapsed, duration, requests, failed; at most every 500 ms) and `TestFinished` (requests, failed; last, unless the run is cancelled).

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `ApiLoadTester` (the measured k6 test) and `ApiWarmup` (the unmeasured warmup: one call at a time with an `HttpClient`, 2 s per call, failing after 10 calls in a row without an answer), both registered by `AddApiLoadTesting()`; `LoadRequest` (union: `Read` or `Write`, each an `ApiCall`) and the result, outcome, samples and progress. |
| `K6/` | Pure: the script, a k6 line into a point, the exit code; `K6OutputLines` reads k6's output as bytes. |
| `Reading/` | The output reader's decision for each line (pure) and its state. |
| `Summary/` | Pure: the points into the result. |
| `ValueObjects/` | The URL, expected status, response field, duration, virtual users, failure limit, and the measured counts and rates. |

The pure code is unit-tested in `PerformanceTester.ApiLoadTesting.Tests`; the integration tests run k6 against the fake reference service.
