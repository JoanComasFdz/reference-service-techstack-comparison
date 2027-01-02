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
| `-b, --database` | none: required | not empty; the service's database; with a profile's `service` section, the tester creates it when it is missing. Without it the command is rejected |
| `-r, --results-folder` | `./test-results` | not empty; created if missing |
| `--warmup-events` | `30000` | 0–100000; the most events the warmup publishes. It stops sooner once the event rate is steady. `compare` ranks only runs with the same limit; `0` skips this part, and its time lost is not measured |
| `--warmup-api-calls` | `60000` | 0–200000; the most calls the warmup makes to each API. It stops sooner once the rate is steady. `compare` ranks only runs with the same limit; `0` skips these parts, and their time lost is not measured |
| `--warmup-fixed` | off | a flag: always run the whole warmup, to repeat a run exactly |
| `--inactivity-timeout` | `120s` | a duration, as `--api-duration` |
| `--warmup-inactivity-timeout` | `30s` | a duration, as `--api-duration` |
| `--rabbitmq-container` | `PERFTEST_RABBITMQ_CONTAINER` (see [Configuration](#configuration)) | not empty |
| `--postgres-container` | `PERFTEST_POSTGRES_CONTAINER` | not empty |
| `--max-api-failures` | `3` | not negative; `0` never aborts |
| `--profile` | none: the reference services' | a service profile file (YAML, see below); read before the run, and every mistake in it is a reason the command is rejected (`Profile error: …`) |

It shows the settings, runs Setup → Warmup → EventTest → ApiTest → WriteApiTest → Teardown → Reporting (see [Orchestration](../PerformanceTester.Orchestration/README.md)) with a progress line during the event and API tests, then prints the results table and where the reports are. The container options choose the containers monitored and reported for this run.

#### Service profiles

A profile tells the tester what to send the service and what to wait for. Without `--profile` a run uses the reference services' profile, built in ([`reference-service.yaml`](../PerformanceTester.Orchestration/Profiles/reference-service.yaml)). Every field is required except a body and `integerField`; unknown fields are rejected.

```yaml
events:
  exchange: orders
  publish:
    routingKey: order.placed
    body:
      orderId: "{{id}}"
      line: "{{cycle:20}}"
  replies:
    routingKey: order.priced
api:
  read:
    method: GET
    path: /orders/latest
    expectedStatus: 200
  write:
    method: POST
    path: /orders
    body:
      orderId: "{{id}}"
    expectedStatus: 201
    integerField: id
```

- `events`: the topic exchange (declared durable), the event the run publishes, and the routing key of the events the service publishes back, one for each event it processed: the event test waits for as many as it published.
- `api`: the read and write API tests' calls, on `localhost` at `--port`. `method` is `GET`, `POST`, `PUT`, `PATCH` or `DELETE`; only `expectedStatus` counts as a success; with `integerField`, the answer must also hold a whole number in that field.
- A body is a mapping or a list, sent as compact JSON, or a string, sent as it is (a block scalar, `body: |`, for text that isn't JSON). Plain values take YAML's types (`201` is a number, `true` a boolean, `~` null); quote one to keep it a string (`"1.0"`), and quote a value that starts with `{{` (`"{{id}}"`), which YAML would otherwise read as a mapping. An anchor (`&event`) and an alias (`*event`) send one body from both the event and an API. A JSON profile is YAML too, and reads the same. Placeholders are filled in for each event or call: `{{id}}` unique in the run, `{{seq}}` its number from 0, `{{now}}` the time (ISO 8601, UTC), `{{pick:a,b,c}}` the value at the number's place in the list, `{{cycle:n}}` 1 to `n` in turn, zero-padded (`001`).

A profile can also have the tester start the service itself, with a `service` section: [`implementations/go/performance-profile.yaml`](../../../implementations/go/performance-profile.yaml) is one. The run then creates the `--database` when it is missing, runs the build steps, starts the service, waits for its ready line, loads the seed file into the database after every time it empties it, and stops the service when the run ends. The service's output goes to `service-<timestamp>.log` in the results folder.

```yaml
service:
  build:
    - command: go
      arguments: [build, -o, orders, .]
  start:
    command: ./orders
    folder: .
  environment:
    DB_HOST: "{{postgres.host}}"
    DB_NAME: "{{postgres.database}}"
    SERVER_PORT: "{{port}}"
  readyLine: HTTP server listening
  startTimeout: 120s
  seed: seed.sql
```

- `start` is required; the rest is optional. A command's `folder`, and `seed`, are relative to the profile's folder, which is also a command's folder when it names none. A program with a `/` is relative to its folder; one without is looked up on the `PATH`. A Docker image is started as a command too: `docker run --rm --network host -e DB_HOST …`, with a `docker build` step before it.
- `environment` tells the service where the tester's containers are (each value a string: quote it, as `"{{port}}"` or `"5432"`): `{{postgres.host}}`, `{{postgres.port}}`, `{{postgres.user}}`, `{{postgres.password}}`, `{{postgres.database}}` (the `--database`), `{{rabbitmq.host}}`, `{{rabbitmq.port}}`, `{{rabbitmq.user}}`, `{{rabbitmq.password}}`, `{{rabbitmq.vhost}}`, `{{rabbitmq.url}}` and `{{port}}` (the `--port`).
- Without `readyLine`, the service is ready once it listens on `--port`. `startTimeout` (default `60s`) is how long it has for both.
- The stored-row counts leave out the rows the seed file loads: the row count right after seeding is subtracted.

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

| Folder | Role |
|---|---|
| (root) | `Program.cs`: `Main`, the bootstrap log, the configuration (read once, parsed by `AppConfiguration.Parse`), the commands and System.CommandLine's invocation. |
| `Hosting/` | `CommandHost`, the composition root: a host per command with only its services, never started, which resolves the class a command runs (the `test` command's `Orchestrator`). |
| `Configuration/` | The configuration's values parsed into what Orchestration takes. |
| `Testing/` | The `test` command (shell): its options parsed into a `TestRequest` with every reason they can't be used (pure), the run, and the lines and exit code it ends with (pure). |
| `Comparing/` | The `compare` command (shell) and its outcome's lines and exit code (pure). |
| `Progress/`, `Screen/` | The progress bar (pure), the console (`ConsoleScreen`, the one shell that writes to it) and the progress line's state machine (`ProgressLine.Transition`, pure). |
| `Ending/` | The lines a command ends with, and its exit code. |
| `Logging/` | The first failure to write the log, and the `[WARN]` it ends the command with. |

The pure code is unit-tested in `PerformanceTester.Cli.Tests`. `PerformanceTester.Cli.E2E` runs the real CLI against a fake reference service, with RabbitMQ and PostgreSQL in Testcontainers (rules: [E2E-TEST-CODE-RULES.md](../PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md)).
