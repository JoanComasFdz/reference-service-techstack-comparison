# PerformanceTester.Orchestration

Runs a performance test against one service: it composes every other slice into Setup → Warmup → EventTest → ApiTest → WriteApiTest → Teardown → Reporting, and writes the report.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Orchestration/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Orchestration, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Orchestration/) of the run, its phases and what each one does, how failures and cancellation end it, and what it reports. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddOrchestration(postgres, rabbitMqConnectionString, rabbitMqManagementPort, containers); // PostgresServer, kernel value objects, MonitoredContainers
var host = builder.Build();                       // never started: nothing in it is hosted

var orchestrator = host.Services.GetRequiredService<Orchestrator>();
var run = await orchestrator.RunAsync(config, progress => { /* TestRunProgress */ }, ct);
// Result<TestReport, TestRunError>: the report (also written to config.ResultsFolder), or the phase that failed and why
```

`TestConfiguration` holds the run's settings, each a value object: event count, the API tests' settings (`ApiSettings`: duration, workers, and how many failed requests in a row abort a test), the service's port and database, warmup limits, mode and timeout, the results folder, and the containers to monitor (`MonitoredContainers`). `ApiSettings.Parse`, `MonitoredContainers.Parse` and `ContainerOverrides.Parse` (the containers a run names in place of the configured ones) take plain values and parse them into the slices' own value objects (`LoadDuration`, `VirtualUsers`, `ConsecutiveFailureLimit`, `RabbitMqContainerName`, `PostgresContainerName`), returning every reason a value is invalid; `PostgresServer` holds the PostgreSQL server's parts, from which `AddOrchestration` builds Setup's connection string. So a caller, such as the CLI, never needs a slice's type ([Slices](../../docs/coding-guidelines/architecture.md#slices)). Cancelling `ct` stops the run and throws `OperationCanceledException`, after Teardown. The event consumer connects in Setup and disconnects in Teardown, so an Orchestrator can run again, one run at a time.

## The run

Each phase hands its output to the next, and the first failure ends the run with a `TestRunError` naming the phase. The measured phases are one LINQ query over `Task<Result<…>>`.

| Phase | What it does | Fails when |
|---|---|---|
| **Setup** | Finds the process listening on the service's port; connects the event consumer to RabbitMQ; warms up the Docker API; clears the database and the queues; connects the publisher. Returns both connections in `Run/ServiceUnderTest`, and only when it succeeds: when a later step fails or the run is cancelled, Setup closes the consumer's connection itself. | The service isn't found in 30 s; the database or the queues can't be cleared; RabbitMQ can't be reached. |
| **Warmup** | Warms up events, then `GET /kpi`, then `POST /instrument-status`, each in batches (500 events, 1,000 calls, the calls through ApiLoadTesting's `ApiWarmup`) that it times. Each part stops once its rate is steady (`Warmup/SteadyRate`: the median of the last 6 batches is less than 3 % above the median of the 6 before) or at its limit (`--warmup-events`, `--warmup-api-calls`); with `WarmupMode.Fixed` it always runs to the limit. A failed or timed-out API call is only logged, but 10 calls in a row without an answer (a connection error, or nothing within 2 s) fail the warmup: the service has stopped answering. A failed publish stops waiting for the batch at once. Then it clears the database and the queues again. Not measured; how much each part did, how long it took, whether it was steady, each batch and the time it lost before full speed (`Warmup/WarmupCost`: the batches' time minus the time the same work takes at the median rate of the last 6 batches, with a 95 % margin from how much those 6 vary) go in the report (`Phase0Warmup`). Why: `docs/jit-warmup-sizing.md`. | Publishing fails; the events aren't consumed before the warmup inactivity timeout; 10 API calls in a row get no answer; clearing fails. |
| **EventTest** | Pauses for `Orchestrator.SettleTime` (2 s), so the warmup's last work (garbage collection, flushing, the clearing) is done; starts the process, system and Docker monitors' recordings (`Run/MonitorRecordings`), which run until the end of WriteApiTest, or until a phase fails or the run is cancelled; then, inside the measured window (`Orchestrator.MeasureInWindowAsync`, the same for the event test and both API tests: read the CPU time, start the clock, do the work, stop the clock, read the CPU time again), reads the service's CPU time (ProcessMonitoring's `ReadCpuTime`) and publishes the events while the service consumes them; a failed publish stops the wait at once (`Events/PublishWhileTracking`), instead of waiting out the inactivity timeout. The tracking returns its throughput samples, which the event test's output (`Run/EventTestOutput`) carries to the report. When the last event is tracked it reads the CPU time again: the difference is the CPU the event test used, exactly (`phase2_consume.cpu_seconds`), to two steps of the CPU clock; when a phase's CPU time spans fewer than 100 steps (1 s on Linux), a warning says its CPU figures are coarse (`Cpu/CpuClockSteps`, pure, decides it). Then it counts the rows the service stored (Setup's `RowCounter`): the database was emptied after the warmup, so a service that stored every event it answered holds one row per event. The count goes in the report (`phase2_consume.events_stored`) and the progress message; a count that doesn't match (`Events/StoredEvents`) is logged as a warning, not a failure, and `compare` doesn't rank the run. | A monitor (process, system or Docker) stops before its first sample, so the run would have no CPU or memory to report; the service's CPU time can't be read (it exited); the events aren't consumed before the inactivity timeout; publishing fails; the rows can't be counted. |
| **ApiTest** | Pauses for `SettleTime`, so the event test's leftover work doesn't land in this test's CPU time and throughput (the monitors keep recording, and the summaries leave the pause out); then runs k6 against `/kpi` (the script goes to the results folder), reading the service's CPU time right before and right after (`phase3_api.cpu_seconds`; the write API test does the same). An abort after consecutive failures is reported as failed, but the run goes on with what it measured. | k6 isn't found or fails; the service's CPU time can't be read. |
| **WriteApiTest** | Clears the database, so every service's write test starts from an empty table, pauses for `SettleTime`, then runs k6 against `POST /instrument-status` for the same duration and workers: each request posts a new `instrument.status.changed` event and expects `201` with the new id. Then it counts the rows the service stored (`phase4_write_api.rows_stored`): every successful write should be one (plus at most one per worker, the request in flight when k6 stopped). Reported apart from the read test (`Phase4WriteApi`); an abort is handled the same way. Right after it the monitors' recordings stop, and their samples go into the run's result. | The database can't be cleared; k6 isn't found or fails; the rows can't be counted. |
| **Teardown** | Closes the publisher's connection, then the event consumer's (the monitors stopped at the end of WriteApiTest). Runs after a successful Setup, once the measured phases end, whatever ended them, and can't be cancelled. Reported as a phase only after a measured run. | — |
| **Reporting** | Takes the monitors' samples from the run, detects the machine, builds the `TestReport` (`TestReportContent.Build`, pure, which also records the tester's version and commit, `tester_version`, and has Reporting's `ReportSummaries.Complete` compute, once, the report's `summary`: every figure the comparison ranks and the chart shows, and its `monitoring`: how completely each monitor sampled the measured window, with why a monitor stopped on its own from `Run/MonitorStops`) and writes the JSON files and the chart. Only after a measured run. | The report or the chart can't be written. |

## Progress

`TestRunProgress` is a Dunet union: `PhaseStarted`, `PhaseCompleted` and `PhaseFailed` (each with the phase and a message), `EventsConsumed` (received and expected, at most every 200 ms) and `ApiRequestsCounted` (elapsed, duration, requests, at most every 500 ms). The event test reports `PhaseCompleted` twice: when the last event arrives, and with the rate once publishing has finished too. Both API tests report `ApiRequestsCounted`. An aborted API test, read or write, is reported as `PhaseFailed`, and the run goes on.

## Structure

| Path | Role |
|---|---|
| `Orchestrator.cs` | Shell: the run. The slices are constructor dependencies; each phase is a private method taking the configuration and the token; `RunPhaseAsync` reports a phase and turns its failure into the run's error. |
| `OrchestratorLogs.cs` | The log events of `Orchestrator`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `TestConfiguration.cs`, `TestRunProgress.cs`, `TestRunError.cs`, `TestPhase.cs` | Public data: the settings, the progress union, the failure, the phases. |
| `ApiSettings.cs`, `MonitoredContainers.cs`, `ContainerOverrides.cs`, `PostgresServer.cs` | Public data, with `Parse` (pure) from plain values: the API tests' settings, the containers to monitor, the containers a run names instead, the PostgreSQL server. |
| `ServiceCollectionExtensions.cs` | `AddOrchestration(...)`: registers every slice and `Orchestrator`. |
| `WarmupMode.cs` | Public data: whether the warmup stops once steady or runs to its limits. |
| `Run/` | `ServiceUnderTest`, what Setup hands over: the service's process ID and the consumer's and publisher's connections, which Teardown closes. What the measured phases produce: `Measured<T>` (what a phase's work produced, with its measured window and the service's CPU time in it), `RunResult`, `WarmupOutput`, `WarmupAmount` and `WarmupBatch`, `EventTestOutput` (with the CPU time and the rows stored), `ApiTestOutput` (with the CPU time), `WriteApiTestOutput` (the write test's `ApiTestOutput` and the rows stored), `RecordedPhases` and `MonitorSamples` (what the monitors recorded, and `MonitorStops`: why a monitor stopped on its own, from the progress each monitor reports: the process exited or wasn't found, the machine couldn't be read, a container's stream gave up). `MonitorRecordings` holds the run's recordings while they run: the event test adds them, they stop together after the write API test, and `await using` stops them when the run ends some other way. |
| `Warmup/` | Pure: `WarmupBatcher` decides batch by batch when a part of the warmup stops (`WarmupPlan`, `BatchState`, `BatchStep`); `SteadyRate` is the stop rule; `WarmupCost` is the time a part lost before full speed. The Orchestrator's `RunInBatchesAsync` is the shell that runs and times the batches. |
| `Cpu/` | `CpuClockSteps` (pure): whether a phase's CPU time spans fewer than 100 steps of the CPU clock, and the error those steps allow (`CoarseCpuTime`); the Orchestrator logs a warning when it does. |
| `Events/` | `StoredEvents` (pure): whether the event test stored one row per event. `PublishWhileTracking`: publishes while tracking waits for the events, stops the tracking when publishing fails, and never returns with the tracking still running. Used by the warmup and the event test. `ConsumedEvents`: what the event test's publishing and tracking returned (the publisher's metrics and the throughput samples). |
| `Progress/` | `RunProgress` (pure: the slices' progress into the run's, throttled) and `EventProgressStep`. |
| `Results/` | `TestReportContent` (pure: the run and the samples into the report). |
| `ValueObjects/` | `WarmupEventsCount` and `WarmupApiCallsCount`. The two inactivity timeouts are the shared kernel's `InactivityTimeout`, which the event consumer takes as it is. The API test's settings are ApiLoadTesting's own `LoadDuration`, `VirtualUsers`, `ConsecutiveFailureLimit` and `TargetUrl`, held by `ApiSettings`, so the CLI's options are checked with the load tester's rules before anything runs. |

The pure code is unit-tested in `PerformanceTester.Orchestration.Tests`. Integration tests (`PerformanceTester.Orchestration.IntegrationTests`) run whole tests against the shared fake reference service (`FakeReferenceService`), with RabbitMQ and PostgreSQL in Testcontainers.

## Troubleshooting

- **"No process found listening on port X":** the service isn't running or listens elsewhere (`lsof -i :8094` on Linux, `netstat -ano | findstr :8094` on Windows).
- **"Inactivity timeout expired":** no event arrived for the timeout. Check the service's logs, the queue bindings in the RabbitMQ management UI, or raise the timeout for a slow service.
- **"k6 was not found":** install k6 (`sudo snap install k6`, `brew install k6`, `choco install k6`).
- **Docker samples missing:** check that Docker runs (`docker ps`) and that the containers have the configured names.
