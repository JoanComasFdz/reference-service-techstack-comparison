# PerformanceTester.Setup

What the test run needs around the service under test: find its process, empty its database, count what it stored, and empty the RabbitMQ queues. Orchestration composes it for the Setup and Warmup phases; no data-collection slice references it. It is the only production project that talks to PostgreSQL (Npgsql). The value objects and `CommandRunner` it uses come from [Infrastructure](../PerformanceTester.Infrastructure/README.md), the shared kernel.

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
```

`AddSetup` throws when the host can't run: `PlatformNotSupportedException` on anything but Linux or Windows, and `ArgumentException` for a PostgreSQL connection string Npgsql rejects or a RabbitMQ connection string without a user and password. Every method throws `OperationCanceledException` when its token is cancelled; every other expected problem is a failure value.

## What each class does

- **`ServiceDiscovery.FindProcessIdAsync(port, timeout)`** checks every second, for up to `timeout`, whether the port is listening, and if so which process listens on it: `lsof -tiTCP:PORT -sTCP:LISTEN`, then `ss -tlnp` as a fallback on Linux; `Get-NetTCPConnection -State Listen` on Windows. Each asks for the listening socket only, so a client connected to the port is never taken for the service. Each query runs through `CommandRunner` with a 5-second limit; one that isn't installed, fails or times out finds nothing, and the next is tried. Fails when no process listened in time.
- **`DatabaseCleaner.ClearAsync(databaseName)`** connects to the database itself (PostgreSQL answers 3D000 when it doesn't exist, so there's no separate check that could go stale), then truncates every table in its `public` schema in one `TRUNCATE … CASCADE`, discovering the tables at run time. If the truncate fails, it tries once more 2 seconds later on a new connection; a missing database or an unreachable server isn't retried. Only the attempt that is tried again is logged, as a warning; the failure it returns is logged by the run. `ClearDatabaseError` says why it failed: `ServerUnreachable`, `DatabaseNotFound` or `RetriesExhausted`; `Describe()` gives a sentence.
- **`RowCounter.CountAsync(databaseName)`** adds up the rows of every table in the database's `public` schema, the tables `DatabaseCleaner` empties, in one query (`Database/CountStatement`: `query_to_xml` runs a `count(*)` on each table, discovered at run time); 0 when there is no table. Every service stores one row per event and per write, so after a phase that started from an empty database the count says whether the service stored the work it answered for. Fails, with a sentence, when the server can't be reached or the database doesn't exist.
- **`QueueCleaner.ClearAllAsync()`** lists the vhost's queues through the RabbitMQ Management HTTP API and purges them all in parallel. The API's address comes from the AMQP connection string: same host, credentials and vhost, on the management port `AddSetup` is given (the CLI's `PERFTEST_RABBITMQ_MANAGEMENT_PORT`, 15672 by default). Fails when the queues can't be listed or any queue can't be purged, naming each one.

## Value objects

`ValueObjects/RowCount` is a count of rows, zero or more. `ValueObjects/PostgresConnectionString` is an Npgsql connection string, shown with its password masked. It is built `From` a `HostName`, `Port`, `DatabaseName`, `Username` and `Password` (Infrastructure's value objects), each value quoted by Npgsql, so a `;` in a password stays in the password. It lives here, not in Infrastructure, because Setup is the only project that connects to PostgreSQL.

## Structure

| Path | Role |
|---|---|
| `ServiceDiscovery.cs`, `DatabaseCleaner.cs`, `RowCounter.cs`, `QueueCleaner.cs` | Shells: the four public classes of the run. Each reads from the outside world (the OS, PostgreSQL, the Management API), calls pure code, and returns a `Result`. |
| `DatabaseCleanerLogs.cs` | The log events of `DatabaseCleaner`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `ClearDatabaseError.cs` | Public data: why clearing a database failed. |
| `ServiceCollectionExtensions.cs` | `AddSetup(…)`: takes both connection strings and the Management API port already parsed, detects the platform, works out the Management API, then registers the four classes and Infrastructure's `CommandRunner` (if no slice has yet). |
| `ProcessFinding/` | `ListeningProcessQuery` (pure union: the command for each platform and how to read its output), `SupportedPlatform` (union: Linux or Windows, detected once by `AddSetup`). |
| `Database/` | `TruncateStatement` (pure: the table query, and the `TRUNCATE` with each name safely quoted), `CountStatement` (the query that adds up the rows of every table). |
| `Queues/` | `ManagementApi` (pure: the API's address, credentials and vhost from the connection string, and its URLs), `PurgeSummary` (pure: the result of purging every queue), `QueuePurge` and `QueueInfo` (records). |
| `Polling/` | `Retry` (runs an attempt until it succeeds, a fixed number of times, waiting between attempts; a failure it isn't told to retry ends it at once; the caller passes in what a retry logs). |
| `ValueObjects/` | `PostgresConnectionString` and `RowCount`, see above. |

The pure code is unit-tested in `PerformanceTester.Setup.Tests`. Integration tests (`PerformanceTester.Setup.IntegrationTests`) run against Testcontainers PostgreSQL and RabbitMQ, and a TCP listener the test opens.
