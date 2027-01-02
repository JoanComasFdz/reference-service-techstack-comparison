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
// Result<MeasuredRun, TestRunError>: the report (also written to config.ResultsFolder) and the run's warnings
// (RunWarning: a coarse CPU time, events not stored, k6 lines unreadable, a monitor that stopped), or the phase that failed and why
```

`TestConfiguration` holds the run's settings, each a value object: event count, the API tests' settings (`ApiSettings`: duration, workers, and how many failed requests in a row abort a test), the service's port and database, warmup limits, mode and timeout, the results folder, the containers to monitor (`MonitoredContainers`), and the service's profile (`ServiceProfile`). `ApiSettings.Parse`, `MonitoredContainers.Parse` and `ContainerOverrides.Parse` (the containers a run names in place of the configured ones) take plain values and parse them into the slices' own value objects (`LoadDuration`, `VirtualUsers`, `ConsecutiveFailureLimit`, `RabbitMqContainerName`, `PostgresContainerName`), returning every reason a value is invalid; `PostgresServer` holds the PostgreSQL server's parts, from which `AddOrchestration` builds Setup's connection string. `ServiceProfile` says what the run sends the service and waits for: the exchange, the event it publishes (routing key and body template), the routing key of the events the service publishes back, and the read and write APIs (`ApiEndpoint`: method, path, optional body, expected status, optional integer field in the answer). Its optional `Service` (`ServiceSetup`) says how the run builds, starts and seeds the service itself: build steps, start command, environment, ready line, start timeout and seed file, launched on the run's port and database (`ToLaunch`). `ServiceProfile.Parse(yaml, folder)` reads one from its YAML text (JSON is YAML too), with relative paths in its `service` section resolved against `folder` (the profile file's), and lists every mistake with where it is (`api.write.expectedStatus: …`); `ServiceProfile.Reference` is the reference services', built in (`Profiles/reference-service.yaml`), which every run without a profile of its own uses. So a caller, such as the CLI, never needs a slice's type ([Slices](../../docs/coding-guidelines/architecture.md#slices)). Cancelling `ct` stops the run and throws `OperationCanceledException`, after Teardown. The event consumer connects in Setup and disconnects in Teardown, so an Orchestrator can run again, one run at a time.

## The run

Each phase hands its output to the next, and the first failure ends the run with a `TestRunError` naming the phase: the measured phases are one LINQ query over `Task<Result<…>>`. Each measured phase pauses for `Orchestrator.SettleTime` (2 s) first, and measures its work inside a window (`MeasureInWindowAsync`): the service's CPU time is read right before and right after it (ProcessMonitoring's `ReadCpuTime`), so its CPU per event or call is exact to two steps of the CPU clock.

| Phase | What it does | Fails when |
|---|---|---|
| **Setup** | When the profile has a `service` section: creates the database when it is missing, builds and starts the service (its output in `service-<timestamp>.log` in the results folder) and waits for its ready line. Then finds the service's process by port, connects the event consumer, warms up the Docker API, clears the database and loads the seed file, counts the seeded rows, clears the queues, connects the publisher (`Run/ServiceUnderTest`). A failure stops the service it started. | The database can't be created; a build step exits with an error; the service exits or doesn't print its ready line in its start timeout; the service isn't found in 30 s (in its start timeout when the run started it, and at once when that service exits first); clearing or seeding fails; RabbitMQ can't be reached. |
| **Warmup** | Events, then the read API, then the write API (for the reference services, `GET /kpi` and `POST /instrument-status`), in timed batches (500 events, 1,000 calls) until the rate is steady (`Warmup/SteadyRate`: the median of the last 6 batches is less than 3 % above the 6 before) or the limit is reached; `WarmupMode.Fixed` runs to the limit. Then clears (and seeds) again. Not measured; each part's batches and the time it lost before full speed (`Warmup/WarmupCost`, with a 95 % margin) go in the report. Why: `docs/jit-warmup-sizing.md`. | Publishing fails; the events aren't consumed before the warmup inactivity timeout; 10 API calls in a row get no answer within 2 s. |
| **EventTest** | Starts the process, system and Docker monitors (`Run/MonitorRecordings`, until the end of WriteApiTest), publishes the events while the service consumes them (`Events/PublishWhileTracking`), then counts the rows stored (`events_stored`), less the seeded rows (`Run/StoredRows`). | A monitor stops before its first sample; the CPU time can't be read; the events aren't consumed before the inactivity timeout; publishing fails; the rows can't be counted. |
| **ApiTest** | Runs k6 against the profile's read API for the duration. An abort after consecutive failures is reported, and the run goes on with what it measured. | k6 isn't found or fails; the CPU time can't be read. |
| **WriteApiTest** | Clears and seeds the database, runs k6 against the profile's write API the same way, then counts the rows stored (`rows_stored`). The monitors stop right after it. | Clearing or seeding fails; k6 isn't found or fails; the rows can't be counted. |
| **Teardown** | Closes the publisher's connection, then the consumer's, then stops the service the run started (`SIGTERM`, killed 10 s later). Runs after a successful Setup whatever ended the measured phases, and can't be cancelled. | — |
| **Reporting** | Builds the `TestReport` (`Results/TestReportContent`, with Reporting's `ReportSummaries.Complete` computing its `summary` and `monitoring`), and writes the JSON report and the chart. Only after a measured run. | The report or the chart can't be written. |

What a run measured but the user should know is a `RunWarning` in `MeasuredRun`, not a failure (`Warnings/RunWarnings`): a coarse CPU time (fewer than 100 clock steps in a phase, `Cpu/CpuClockSteps`), rows not stored as answered (`Events/StoredEvents`), k6 lines that couldn't be read, a monitor that stopped on its own. `compare` flags and doesn't rank a run whose rows weren't stored or whose service or system monitor stopped.

## Progress

`TestRunProgress` is a Dunet union: `PhaseStarted`, `PhaseCompleted` and `PhaseFailed` (each with the phase and a message), `EventsConsumed` (received and expected, at most every 200 ms) and `ApiRequestsCounted` (elapsed, duration, requests, at most every 500 ms). The event test reports `PhaseCompleted` twice: when the last event arrives, and with the rate once publishing has finished too. Both API tests report `ApiRequestsCounted`. An aborted API test, read or write, is reported as `PhaseFailed`, and the run goes on.

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `Orchestrator` (the use case, registered by `AddOrchestration(...)` with every slice), its settings with their `Parse` (`TestConfiguration`, `ApiSettings`, `MonitoredContainers`, `ContainerOverrides`, `PostgresServer`, `WarmupMode`, `ServiceProfile` with its `ApiEndpoint` and `ServiceSetup`), and what it returns and reports (`TestRunProgress`, `TestRunError`, `TestPhase`). |
| `Profiles/` | Pure: reading a profile's YAML as a JSON tree (`ProfileYaml`), then its fields (`ProfileSections`, its `service` section in `ServiceSetupSection`, the field checks in `ProfileFields`), and the built-in reference profile, embedded in the assembly. |
| `Run/` | What the phases hand each other: the service under test, each phase's output, the monitors' recordings and why one stopped, and the stored rows less the seeded ones. |
| `Warmup/` | Pure: when a part of the warmup stops, and its time lost. |
| `Events/` | Publishing while tracking (a static shell), and whether the events were stored (pure). |
| `Cpu/`, `Warnings/`, `Progress/`, `Results/` | Pure: a coarse CPU time, the run's warnings, the slices' progress into the run's, the report's content and the tester's version. |
| `ValueObjects/` | The warmup limits and a profile's API path. The API test's settings are ApiLoadTesting's own value objects, held by `ApiSettings`. |

The pure code is unit-tested in `PerformanceTester.Orchestration.Tests`; the integration tests run whole tests against the fake reference service, with RabbitMQ and PostgreSQL in Testcontainers.

## Troubleshooting

- **"No process found listening on port X":** the service isn't running or listens elsewhere (`lsof -i :8094` on Linux, `netstat -ano | findstr :8094` on Windows).
- **"Inactivity timeout expired":** no event arrived for the timeout. Check the service's logs, the queue bindings in the RabbitMQ management UI, or raise the timeout for a slow service.
- **"k6 was not found":** install k6 (`sudo snap install k6`, `brew install k6`, `choco install k6`).
- **Docker samples missing:** check that Docker runs (`docker ps`) and that the containers have the configured names.
