# PerformanceTester.Cli

The `performance-tester` command line: `test` runs a performance test against one service, `compare` writes one comparison of every test run in a results folder.

For an animated walkthrough of what happens when you type a command, how the options are parsed, how a test run's progress line stays at the bottom while the log scrolls, and how each command ends, open [how-it-works.html](how-it-works.html) in a browser.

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
| `-b, --database` | `defaultdb` | not empty |
| `-r, --results-folder` | `./test-results` | not empty; created if missing |
| `--warmup-events` | `200` | 0–10000 |
| `--warmup-api-calls` | `10` | 0–1000 |
| `--inactivity-timeout` | `120s` | a duration, as `--api-duration` |
| `--warmup-inactivity-timeout` | `30s` | a duration |
| `--rabbitmq-container` | the configuration's (`PERFTEST_RABBITMQ_CONTAINER`, else `performancetest-rabbitmq`) | not empty |
| `--postgres-container` | the configuration's (`PERFTEST_POSTGRES_CONTAINER`, else `performancetest-postgres`) | not empty |
| `--max-api-failures` | `3` | not negative; `0` never aborts |

It shows the settings, runs Setup → Warmup → EventTest → ApiTest → Teardown → Reporting (see [Orchestration](../PerformanceTester.Orchestration/README.md)) with a progress line during the event and API tests, then the results table and where the reports are.

### `compare`

`-f, --folder` (default `./test-results`, must exist): reads every report in it and writes `test-report-<timestamp>-summary.md` next to them. It needs neither RabbitMQ nor PostgreSQL.

### Configuration

Where RabbitMQ and PostgreSQL are, by increasing precedence: environment variables without a prefix (`RABBITMQ_HOST`, shared with the reference services), `appsettings.json` next to the executable (logging), and `PERFTEST_` environment variables (`PERFTEST_RABBITMQ_HOST`). Keys: `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB`, `RABBITMQ_HOST`, `RABBITMQ_PORT`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, `RABBITMQ_VHOST`, `RABBITMQ_CONTAINER`, `POSTGRES_CONTAINER`; each defaults to docker-compose.yml's value. The configuration is only checked by `test`.

### Exit codes

| Code | When |
|---|---|
| `0` | The command did what it was asked (a test run whose API test was aborted included: it warns). |
| `1` | An option, the configuration or the folder was rejected; the comparison couldn't read the reports or write its file; nothing to compare; a parse error (System.CommandLine's); or an unexpected exception (System.CommandLine prints it). |
| `3` | A phase of the test run failed: `[ERROR] <Phase> failed: <reason>`. |
| `130` | Ctrl+C. |

Everything the CLI prints (numbers, durations, rates, percentages) is in the invariant culture, whatever the machine's, and so are the log's lines, on the console and in the log file (`logs/performance-tester-<date>.log`). The help and System.CommandLine's own messages are in English on every machine: `Main` sets the UI culture to the invariant culture, which System.CommandLine would otherwise follow (`Optionen:` on a German machine).

## Structure

The root holds the entry point; the rest is grouped by concept. Shell classes gather, call pure code and act; pure code is static classes with no suffix.

| Path | Role |
|---|---|
| `Program.cs` | Shell: `Main`. The bootstrap log, the configuration (read once, parsed by `AppConfiguration.Parse`), the commands, and System.CommandLine's invocation. |
| `Hosting/CommandHost.cs` | Shell: builds a host per command with only its services (it doesn't start it: the Orchestrator starts it in Setup and stops it in Teardown; compare has no hosted services); the composition root (the one place that resolves a service, the command's runner). |
| `Hosting/ServiceCollectionExtensions.cs` | `AddTestRunner(request)` (Orchestration and `TestRunner`), `AddComparisonRunner()` (Reporting and `ComparisonRunner`). |
| `Configuration/AppConfiguration.cs` | Data, and `Parse` (pure): the configuration's values into connection strings and container names. |
| `Testing/TestCommand.cs` | Shell: the `test` command, its options and its action. |
| `Testing/TestOptionValues.cs`, `TestRequest.cs`, `TestOutcome.cs` | Data: the options as typed; the validated request; how the run ended (union: measured, failed, cancelled). |
| `Testing/TestOptions.cs` | Pure: the configuration and the options into a `TestRequest`, or the first reason they can't be used. |
| `Testing/TestRunner.cs` | Shell: runs the `Orchestrator`, drives the progress line, prints the ending. |
| `Testing/TestOutput.cs`, `ConfigurationTable.cs`, `ResultsTable.cs`, `Durations.cs` | Pure: the lines the test command prints, and its exit code. |
| `Comparing/CompareCommand.cs`, `ComparisonRunner.cs` | Shell: the `compare` command; reads the reports and writes the comparison. |
| `Comparing/CompareOutcome.cs`, `CompareOutput.cs` | Data (union: saved, unwritable, nothing to compare, unreadable, cancelled) and pure: the lines and the exit code. |
| `Progress/ProgressBar.cs` | Pure: a `TestRunProgress` into the progress line to show, hide or leave. |
| `Screen/ConsoleScreen.cs`, `ProgressAwareConsoleSink.cs` | Shell: the one console, shared by the log's sink and the commands. |
| `Screen/ProgressLine.cs` | Pure: the progress line's state machine (`Transition(state, command)` → next state and console actions). |
| `Screen/ConsoleLine.cs`, `ConsoleText.cs`, `ConsoleLines.cs`, `ScreenCommand.cs`, `ScreenAction.cs`, `ProgressLineState.cs`, `ScreenStep.cs` | Data, and pure builders for each kind of line (`[OK]`, `[WARN]`, `[ERROR]`, headings, table rows). |
| `Ending/CommandEnding.cs`, `ExitCode.cs` | Data: the lines a command ends with, and its exit code. |

The pure code is unit-tested in `PerformanceTester.Cli.Tests`, whose folders mirror these. `PerformanceTester.Cli.E2E` runs the real CLI against a fake reference service, with RabbitMQ and PostgreSQL in Testcontainers (rules: [E2E-TEST-CODE-RULES.md](../PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md)).
