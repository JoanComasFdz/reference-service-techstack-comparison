# PerformanceTester.Setup

What the test run needs around the service under test: build and start it when the run is to start it itself, create and seed its database, find its process, empty its database, count what it stored, and empty the RabbitMQ queues. Orchestration composes it for the Setup and Warmup phases; no data-collection slice references it. It is the only production project that talks to PostgreSQL (Npgsql). The value objects and `CommandRunner` it uses come from [Infrastructure](../PerformanceTester.Infrastructure/README.md), the shared kernel.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Setup/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Setup, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Setup/) of the process search, the database clearing, the queue purge and the retry. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
var postgres = PostgresConnectionString.Of(host, port, database, username, password);      // or .Parse(text)
var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost:5672").OrThrow(); // or .Parse(user, password, host, port, vhost)
builder.Services.AddSetup(postgres, rabbitMq, managementPort);   // managementPort: the Management API's Port
var host = builder.Build();

var discovery = host.Services.GetRequiredService<ServiceDiscovery>();
var processId = await discovery.FindProcessIdAsync(port, TimeSpan.FromSeconds(30), ct); // Result<ProcessId, string>

var databaseCleaner = host.Services.GetRequiredService<DatabaseCleaner>();
var cleared = await databaseCleaner.ClearAsync(databaseName, ct);   // Result<Unit, ClearDatabaseError>

var rowCounter = host.Services.GetRequiredService<RowCounter>();
var rows = await rowCounter.CountAsync(databaseName, ct);           // Result<RowCount, string>

var queueCleaner = host.Services.GetRequiredService<QueueCleaner>();
var purged = await queueCleaner.ClearAllAsync(ct);                   // Result<Unit, string>

var databaseCreator = host.Services.GetRequiredService<DatabaseCreator>();
var created = await databaseCreator.CreateIfMissingAsync(databaseName, ct);  // Result<Unit, string>

var databaseSeeder = host.Services.GetRequiredService<DatabaseSeeder>();
var seeded = await databaseSeeder.SeedAsync(databaseName, seedFile, ct);    // Result<Unit, string>

var launcher = host.Services.GetRequiredService<ServiceLauncher>();
var launch = new ServiceLaunch(port, databaseName, build, start, environment, readyLine, startTimeout);
var launched = await launcher.LaunchAsync(launch, logFile, ct);             // Result<RunningService, string>
await using var service = launched.OrThrow();                               // StopAsync when the run ends
```

`AddSetup` throws when the host can't run: `PlatformNotSupportedException` on anything but Linux or Windows, and `ArgumentException` for a PostgreSQL connection string Npgsql rejects or a RabbitMQ connection string without a user and password. Every method throws `OperationCanceledException` when its token is cancelled; every other expected problem is a failure value.

## What each class does

- **`ServiceDiscovery.FindProcessIdAsync(port, timeout)`** checks every second, for up to `timeout`, whether the port is listening, and if so which process listens on it: `lsof -tiTCP:PORT -sTCP:LISTEN`, then `ss -tlnp` as a fallback on Linux; `Get-NetTCPConnection -State Listen` on Windows. Each asks for the listening socket only, so a client connected to the port is never taken for the service. Each query runs through `CommandRunner` with a 5-second limit; one that isn't installed, fails or times out finds nothing, and the next is tried. Fails when no process listened in time.
- **`DatabaseCleaner.ClearAsync(databaseName)`** connects to the database itself (PostgreSQL answers 3D000 when it doesn't exist, so there's no separate check that could go stale), then truncates every table in its `public` schema in one `TRUNCATE … CASCADE`, discovering the tables at run time. If the truncate fails, it tries once more 2 seconds later on a new connection; a missing database or an unreachable server isn't retried. Only the attempt that is tried again is logged, as a warning; the failure it returns is logged by the run. `ClearDatabaseError` says why it failed: `ServerUnreachable`, `DatabaseNotFound` or `RetriesExhausted`; `Describe()` gives a sentence.
- **`RowCounter.CountAsync(databaseName)`** adds up the rows of every table in the database's `public` schema, the tables `DatabaseCleaner` empties, in one query (`Database/CountStatement`: `query_to_xml` runs a `count(*)` on each table, discovered at run time); 0 when there is no table. Every service stores one row per event and per write, so after a phase that started from an empty database the count says whether the service stored the work it answered for. Fails, with a sentence, when the server can't be reached or the database doesn't exist.
- **`DatabaseCreator.CreateIfMissingAsync(databaseName)`** connects to the server's `postgres` database and runs `CREATE DATABASE`, the name quoted. PostgreSQL's answer that it exists (42P04) is a success, so a database that exists keeps its rows and no check can go stale. Fails when the server can't be reached or refuses.
- **`DatabaseSeeder.SeedAsync(databaseName, seedFile)`** reads the SQL file and runs it in one transaction, so a statement that fails leaves the database as it was. Fails, naming the file, when it can't be read or a statement fails.
- **`ServiceLauncher.LaunchAsync(launch, logFile)`** runs the build steps in order, each until it exits (no time limit: a first build downloads its dependencies); the first that exits with an error fails the launch, and the service isn't started. Then it starts the service, and waits until it prints its ready line, exits, or its start timeout passes, whichever comes first; without a ready line it returns as soon as the service started. The build steps and the service get the tester's environment plus the launch's variables, whose placeholders are filled in with where the tester's PostgreSQL and RabbitMQ are and the launch's port and database: `{{postgres.host}}`, `{{postgres.port}}`, `{{postgres.user}}`, `{{postgres.password}}`, `{{postgres.database}}`, `{{rabbitmq.host}}`, `{{rabbitmq.port}}`, `{{rabbitmq.user}}`, `{{rabbitmq.password}}`, `{{rabbitmq.vhost}}`, `{{rabbitmq.url}}` and `{{port}}`. Everything the steps and the service print goes to the log file, with the commands and what the launcher did to the service as `[performance-tester]` lines. A program with a `/` (`./orders`) is relative to its folder; one without is looked up on the `PATH`. A failure names the command or the log file; a service that failed to become ready is stopped first.
- **`RunningService.RunUnlessExitedAsync(work, ct)`** runs `work` (a `Func<CancellationToken, Task<Result<T, string>>>`) while the service runs: when the service exits first, it cancels the work and fails with "The service exited with <code> before it was ready; its output is in <log file>". The Orchestrator waits for the service's port this way, so a service that crashes at startup fails the run at once rather than at the end of its start timeout.
- **`RunningService.StopAsync()`** sends `SIGTERM` to the service and to the processes it started (`docker run` passes it on to its container), kills the service when it hasn't ended 10 seconds later, then kills whichever of those processes is still running, and closes the log file. It never waits for a process the service left behind. On Windows it kills the service and its children. A second call does nothing.
- **`QueueCleaner.ClearAllAsync()`** lists the vhost's queues through the RabbitMQ Management HTTP API and purges them all in parallel. The API's address comes from the AMQP connection string: same host, credentials and vhost, on the management port `AddSetup` is given (the CLI's `PERFTEST_RABBITMQ_MANAGEMENT_PORT`, 15672 by default). Fails when the queues can't be listed or any queue can't be purged, naming each one.

## Value objects

`ValueObjects/RowCount` is a count of rows, zero or more. A launch's values are parsed where a profile is read: `CommandName` and `ReadyLine` (not empty), `WorkingFolder`, `SeedFile` and `ServiceLogFile` (absolute paths; whether they exist is found out where they are used), `EnvironmentVariableName` (letters, digits and `_`, not starting with a digit), `EnvironmentValue` (text whose placeholders are all known ones) and `StartTimeout` (a duration, `60s`, above zero). `ValueObjects/PostgresConnectionString` is an Npgsql connection string, shown with its password masked. It is built `From` a `HostName`, `Port`, `DatabaseName`, `Username` and `Password` (Infrastructure's value objects), each value quoted by Npgsql, so a `;` in a password stays in the password. It lives here, not in Infrastructure, because Setup is the only project that connects to PostgreSQL.

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `ServiceDiscovery`, `DatabaseCleaner`, `RowCounter`, `QueueCleaner`, `DatabaseCreator`, `DatabaseSeeder` and `ServiceLauncher` (registered by `AddSetup(...)`), `ClearDatabaseError`, the launch (`ServiceLaunch`, `LaunchCommand`, `EnvironmentSetting`) and the `RunningService` it returns. |
| `Launching/` | Starting a launch's commands, waiting for them to exit, the processes they started, their output in the log file, and the values the environment's placeholders stand for. |
| `ProcessFinding/` | Pure: the command that lists listening ports on each platform, and how to read its output. |
| `Database/` | Pure: the statements that list, truncate and count the tables, and the one that creates a database. |
| `Queues/` | Pure: the Management API's address and URLs, and what a purge returned. |
| `Polling/` | `Retry`: runs an attempt until it succeeds, waiting between attempts. |
| `ValueObjects/` | `PostgresConnectionString`, `RowCount`, and the launch's values. |

The pure code is unit-tested in `PerformanceTester.Setup.Tests`; the integration tests run against Testcontainers PostgreSQL and RabbitMQ.
