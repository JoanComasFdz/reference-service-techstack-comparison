# PerformanceTester.Cli

The `performance-tester` command line: `test` runs a performance test against one service, `compare` writes one comparison of every test run in a results folder. This README is the reference for its commands, options, configuration and exit codes.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Cli/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of the CLI, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Cli/) of what happens when you type a command, how the options are parsed, how the progress line stays at the bottom, and how each command ends. Its source is [how-it-works.html](how-it-works.html).

## Usage

```bash
cd performance-tester-dotnet

# Test a service that is running (here the Go one)
dotnet run --project src/PerformanceTester.Cli -- test --port 8094 --database go_db --events 1000 --api-duration 30s

# Compare every test run in a folder
dotnet run --project src/PerformanceTester.Cli -- compare --folder ./test-results

# The options and their defaults
dotnet run --project src/PerformanceTester.Cli -- test --help
```

### `test`

| Option | Default | Rule |
|---|---|---|
| `-e, --events` | `10000` | not negative |
| `-d, --api-duration` | `30s` | `<number><unit>`, unit `s`, `m` or `h` |
| `-w, --api-workers` | `1` | 1–1000 |
| `-p, --port` | `8080` | 1–65535 |
| `-b, --database` | none: required | not empty; the service's database, as in `scripts/infrastructure/create-databases.sql`. Without it the command is rejected |
| `-r, --results-folder` | `./test-results` | not empty; created if missing |
| `--warmup-events` | `30000` | 0–100000; the most events the warmup publishes. It stops sooner once the event rate is steady. `compare` ranks only runs with the same limit; `0` skips this part, and its time lost is not measured |
| `--warmup-api-calls` | `60000` | 0–200000; the most calls the warmup makes to each API. It stops sooner once the rate is steady. `compare` ranks only runs with the same limit; `0` skips these parts, and their time lost is not measured |
| `--warmup-fixed` | off | a flag: always run the whole warmup, to repeat a run exactly |
| `--inactivity-timeout` | `120s` | a duration, as `--api-duration` |
| `--warmup-inactivity-timeout` | `30s` | a duration, as `--api-duration` |
| `--rabbitmq-container` | `PERFTEST_RABBITMQ_CONTAINER` (see [Configuration](#configuration)) | not empty |
| `--postgres-container` | `PERFTEST_POSTGRES_CONTAINER` | not empty |
| `--max-api-failures` | `3` | not negative; `0` never aborts |

It shows the settings, runs Setup → Warmup → EventTest → ApiTest → WriteApiTest → Teardown → Reporting (see [Orchestration](../PerformanceTester.Orchestration/README.md)) with a progress line during the event and API tests, then prints the results table and where the reports are. The container options choose the containers monitored and reported for this run.

### `compare`

`-f, --folder` (default `./test-results`; a folder that isn't there ends with `Results folder not found`, exit 1): reads every report in it and writes `test-report-<timestamp>-summary.md` next to them. It needs neither RabbitMQ nor PostgreSQL.

### Configuration

Where RabbitMQ and PostgreSQL are, by increasing precedence: environment variables without a prefix (`RABBITMQ_HOST`, shared with the reference services), `appsettings.json` next to the executable (it configures the log), and `PERFTEST_` environment variables (`PERFTEST_RABBITMQ_HOST`). The defaults match `docker-compose.yml`.

| Variable | Default |
|---|---|
| `PERFTEST_POSTGRES_HOST`, `_PORT`, `_USER`, `_PASSWORD`, `_DB` | `localhost`, `5432`, `admin`, `admin`, `postgres` |
| `PERFTEST_RABBITMQ_HOST`, `_PORT`, `_USER`, `_PASSWORD` | `localhost`, `5672`, `admin`, `admin` |
| `PERFTEST_RABBITMQ_VHOST` | `/`. `test` purges every queue of this vhost before it measures. |
| `PERFTEST_RABBITMQ_MANAGEMENT_PORT` | `15672`: the Management HTTP API on the RabbitMQ host, which `test` purges the queues through. |
| `PERFTEST_RABBITMQ_CONTAINER`, `PERFTEST_POSTGRES_CONTAINER` | `performancetest-rabbitmq`, `performancetest-postgres` |

Only `test` checks these values; `compare` ignores them. An `appsettings.json` that isn't valid JSON stops every command with `Configuration error`.

### Exit codes

| Code | When |
|---|---|
| `0` | The command did what it was asked. |
| `1` | An option, the configuration or the folder was rejected; the comparison couldn't read the reports or write its file; there was nothing to compare; System.CommandLine reported a parse error or an unexpected exception. |
| `3` | A phase of the test run failed: `[ERROR] <Phase> failed: <reason>`. |
| `4` | The test run finished and saved its reports, but the API or write API test was aborted after `--max-api-failures` consecutive failed requests: `[WARN] API test aborted after …`. Its API numbers are partial; the reports record the abort and `compare` ranks the run last. |
| `130` | Ctrl+C (or SIGTERM). The run stops, disconnects in Teardown and prints `[WARN] Test cancelled by user`; it has up to 30 s for that (`Program.CancellationGrace`, System.CommandLine's default of 2 s cut it off) before the process ends anyway. |

Everything the CLI prints (numbers, durations, rates, percentages) is in the invariant culture, whatever the machine's, and so is the log. The log goes to its file only (`logs/performance-tester-<date>.log`), never to the terminal: the terminal shows the settings, the progress line, the results and what you should know about the run, as `[WARN]` lines (a coarse CPU figure, events the service didn't store, k6 lines that couldn't be read). The log file's lines of a test run also carry the run and its phase: `2026-12-26 10:15:02.114 +01:00 [INF] [run 7f3a…] [Teardown] Teardown complete`. A log that can't be written (a full disk, a `logs` folder that can't be created) never changes how a command ends: the command finishes with its own exit code, and one last line, on standard error, says `[WARN] The log file couldn't be written, so the log is incomplete: <reason>`. The help and System.CommandLine's own messages are in English on every machine: `Main` sets the UI culture to the invariant culture, which System.CommandLine would otherwise follow (`Optionen:` on a German machine).

## Structure

| Path | Role |
|---|---|
| `Program.cs` | Shell: `Main`. The bootstrap log and closing it, the configuration (read once, parsed by `AppConfiguration.Parse`), the commands, and System.CommandLine's invocation. |
| `Hosting/CommandHost.cs` | Shell: builds a host per command with only its services, and is the composition root (the one place that resolves a service: the `Orchestrator` the `test` command runs). It never starts the host: no command has a hosted service (the Orchestrator connects the event consumer in Setup and disconnects it in Teardown). |
| `Hosting/ServiceCollectionExtensions.cs` | `AddTestRun(request)`: Orchestration, which registers the `Orchestrator`. `compare` has no host: Reporting's loader and comparison writer are static. |
| `Configuration/AppConfiguration.cs` | Data, and `Parse` (pure): the configuration's values into the PostgreSQL server (Orchestration's `PostgresServer`), the RabbitMQ connection string and the containers to monitor (`MonitoredContainers.Parse`). |
| `Testing/TestCommand.cs` | Shell: the `test` command, its options and its action: runs the `Orchestrator`, drives the progress line, prints the ending. |
| `Testing/TestOptionValues.cs`, `TestRequest.cs`, `TestOutcome.cs` | Data: the options as typed; the validated request; how the run ended (union: measured, failed, cancelled). |
| `Testing/TestOptions.cs` | Pure: the configuration and the options into a `TestRequest`, or every reason they can't be used (`Validation.Combine`). The API's options and the container options go to Orchestration as typed (`ApiSettings.Parse`, `ContainerOverrides.Parse`): the CLI never sees a slice's value objects. |
| `Testing/TestOutput.cs`, `ConfigurationTable.cs`, `ResultsTable.cs`, `Durations.cs` | Pure: the lines the `test` command prints, and its exit code. |
| `Comparing/CompareCommand.cs` | Shell: the `compare` command; reads the reports and writes the comparison through Reporting's static classes. |
| `Comparing/CompareOutcome.cs`, `CompareOutput.cs` | Data (union: saved, unwritable, nothing to compare, unreadable, cancelled) and pure: the lines and the exit code. |
| `Progress/ProgressBar.cs` | Pure: a `TestRunProgress` into the progress line to show, hide or leave. |
| `Screen/ConsoleScreen.cs` | Shell: the one console, for the commands' lines and the progress line. |
| `Screen/ProgressLine.cs` | Pure: the progress line's state machine (`Transition(state, command)` → next state and console actions). |
| `Screen/ConsoleLine.cs`, `ConsoleText.cs`, `ConsoleLines.cs`, `ScreenCommand.cs`, `ScreenAction.cs`, `ProgressLineState.cs`, `ScreenStep.cs` | Data, and pure builders for each kind of line (`[OK]`, `[WARN]`, `[ERROR]`, headings, table rows). |
| `Ending/CommandEnding.cs`, `ExitCode.cs` | Data: the lines a command ends with, and its exit code. |
| `Logging/LogWriteFailures.cs` | Shell: the first time the log couldn't be written, from Serilog's `SelfLog` or from closing the log in `Program`. |
| `Logging/IncompleteLog.cs` | Pure: that failure into the `[WARN]` line the command ends with. |

The pure code is unit-tested in `PerformanceTester.Cli.Tests`. `PerformanceTester.Cli.E2E` runs the real CLI against a fake reference service, with RabbitMQ and PostgreSQL in Testcontainers (rules: [E2E-TEST-CODE-RULES.md](../PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md)).
