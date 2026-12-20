# PerformanceTester.Infrastructure

What the test run needs around the service under test: find its process, empty its database, and empty the RabbitMQ queues. It also holds what several slices share: the value objects, and `CommandRunner`, which runs a short command with a time limit.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Infrastructure/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Infrastructure, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Infrastructure/) of the process search, the database clearing, the queue purge and the retry. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
var postgres = PostgresConnectionString.From(host, port, database, username, password);      // or .Parse(text)
var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost:5672").OrThrow(); // or .From(...)
builder.Services.AddInfrastructure(postgres, rabbitMq);   // optional 3rd: the Management API port
var host = builder.Build();

var discovery = host.Services.GetRequiredService<ServiceDiscovery>();
var processId = await discovery.FindProcessIdAsync(port, TimeSpan.FromSeconds(30), ct); // Result<ProcessId, string>

var databaseCleaner = host.Services.GetRequiredService<DatabaseCleaner>();
var cleared = await databaseCleaner.ClearAsync(databaseName, ct);   // Result<Unit, ClearDatabaseError>

var queueCleaner = host.Services.GetRequiredService<QueueCleaner>();
var purged = await queueCleaner.ClearAllAsync(ct);                   // Result<Unit, string>
```

`AddInfrastructure` throws when the host can't run: `PlatformNotSupportedException` on anything but Linux or Windows, and `ArgumentException` for a PostgreSQL connection string Npgsql rejects or a RabbitMQ connection string without a user and password. Every method throws `OperationCanceledException` when its token is cancelled; every other expected problem is a failure value.

## What each class does

- **`ServiceDiscovery.FindProcessIdAsync(port, timeout)`** checks every second, for up to `timeout`, whether the port is listening, and if so which process owns it: `lsof -ti :PORT`, then `ss -tlnp` as a fallback on Linux; `Get-NetTCPConnection` on Windows. Each query runs through `CommandRunner` with a 5-second limit; one that isn't installed, fails or times out finds nothing, and the next is tried. Fails when no process listened in time.
- **`DatabaseCleaner.ClearAsync(databaseName)`** checks that the database exists, then truncates every table in its `public` schema in one `TRUNCATE … CASCADE`, discovering the tables at run time. If PostgreSQL reports an error, it tries once more 2 seconds later. `ClearDatabaseError` says why it failed: `ServerUnreachable`, `DatabaseNotFound` or `RetriesExhausted`; `Describe()` gives a sentence.
- **`CommandRunner.RunAsync(fileName, arguments, timeout)`** runs a short command and returns what it printed (`Result<string, string>`): a failure, with the reason, when it isn't installed, exits with an error (its standard error is in the reason), or runs past `timeout`, when it is stopped with its child processes. Every short command the tester runs goes through it: service discovery's queries here, and SystemMonitoring's PowerShell check and machine detection (`lsblk`, PowerShell). Long-lived processes (k6, the PowerShell sampling session) are run by their own slices.
- **`QueueCleaner.ClearAllAsync()`** lists the vhost's queues through the RabbitMQ Management HTTP API and purges them all in parallel. The API's address comes from the AMQP connection string: same host, credentials and vhost; unless given, port the AMQP port + 1 for AMQP ports 20000–29999 (the test containers) and 15672 for any other. Fails when the queues can't be listed or any queue can't be purged, naming each one.

## Shared value objects

`ValueObjects/` holds the value objects used by several slices: `ProcessId`, `Port`, `DatabaseName`, `EventCount`, `EventsPerSecond`, `CpuCount`, `CpuPercent`, `MemoryMB`, `Url`, `RabbitMqConnectionString` (an `amqp://` or `amqps://` URI, shown with its credentials masked), `PostgresConnectionString` (an Npgsql connection string, shown with its password masked), `HostName`, `Username` and `Password` (the parts both connection strings are built `From`, with every value escaped or quoted, so a `;` or `@` in a password stays in the password), and the bases `NonEmptyString`, `NonNegativeInt` and `NonNegativeDouble`.

They follow the [value object rules](../../docs/coding-guidelines/project-rules.md#value-objects); `ToString()` writes numbers in the invariant culture. `NonNegativeInt` and `NonNegativeDouble` compare but do no arithmetic, because a difference of two counts can be negative: compute on `.Value` and parse the result again.

## Structure

| Path | Role |
|---|---|
| `ServiceDiscovery.cs`, `DatabaseCleaner.cs`, `QueueCleaner.cs` | Shells: the three public classes of the run. Each reads from the outside world (the OS, PostgreSQL, the Management API), calls pure code, and returns a `Result`. |
| `ClearDatabaseError.cs` | Public data: why clearing a database failed. |
| `ServiceCollectionExtensions.cs` | `AddInfrastructure(…)`: takes both connection strings already parsed, detects the platform, works out the Management API, then registers the three classes and `CommandRunner`. |
| `ProcessFinding/` | `ListeningProcessQuery` (pure union: the command for each platform and how to read its output), `SupportedPlatform` (union: Linux or Windows, detected once by `AddInfrastructure`). |
| `Commands/` | `CommandRunner` (shell, public): runs a short command with a time limit; every way it can fail is a `Result` failure. |
| `Database/` | `TruncateStatement` (pure: the table query, and the `TRUNCATE` with each name safely quoted). |
| `Queues/` | `ManagementApi` (pure: the API's address, credentials and vhost from the connection string, and its URLs), `PurgeSummary` (pure: the result of purging every queue), `QueuePurge` and `QueueInfo` (records). |
| `Text/` | `ControlCharacters.Clean` (pure): text from outside the tester (a process's name, a file someone edited) on one line, each run of control characters a space. Used by ProcessMonitoring's `ServiceName` and Reporting's loader. |
| `Polling/` | `Retry` (runs an attempt until it succeeds, a fixed number of times, waiting between attempts) and the lazy async operators it is built from. |
| `ValueObjects/` | See above. |

The pure code is unit-tested in `PerformanceTester.Infrastructure.Tests`. Integration tests (`PerformanceTester.Infrastructure.IntegrationTests`) run against Testcontainers PostgreSQL and RabbitMQ, and a TCP listener the test opens; `CommandRunnerTests` run real commands (output, not installed, failing, timing out) without containers.
