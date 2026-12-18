# PerformanceTester.Infrastructure

What the test run needs around the service under test: find its process, empty its database, and empty the RabbitMQ queues. It also holds the value objects that several slices share.

For an animated walkthrough of the process search, the database clearing, the queue purge and the retry, open [how-it-works.html](how-it-works.html) in a browser.

## Usage

```csharp
builder.Services.AddInfrastructure(
    postgresConnectionString: "Host=localhost;Username=admin;Password=admin",
    rabbitMqConnectionString: "amqp://admin:admin@localhost:5672");   // optional 3rd: the Management API port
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

- **`ServiceDiscovery.FindProcessIdAsync(port, timeout)`** checks every second, for up to `timeout`, whether the port is listening, and if so which process owns it: `lsof -ti :PORT`, then `ss -tlnp` as a fallback on Linux; `Get-NetTCPConnection` on Windows. A command that isn't installed is skipped. Fails when no process listened in time.
- **`DatabaseCleaner.ClearAsync(databaseName)`** checks that the database exists, then truncates every table in its `public` schema in one `TRUNCATE … CASCADE`, discovering the tables at run time. If PostgreSQL reports an error, it tries once more 2 seconds later. `ClearDatabaseError` says why it failed: `ServerUnreachable`, `DatabaseNotFound` or `RetriesExhausted`; `Describe()` gives a sentence.
- **`QueueCleaner.ClearAllAsync()`** lists the vhost's queues through the RabbitMQ Management HTTP API and purges them all in parallel. The API's address comes from the AMQP connection string: same host, credentials and vhost; port 15672 for AMQP 5672, the AMQP port + 1 for 20000–29999 (the test containers), unless given. Fails when the queues can't be listed or any queue can't be purged, naming each one.

## Shared value objects

`ValueObjects/` holds the value objects used by several slices: `ProcessId`, `Port`, `DatabaseName`, `EventCount`, `EventsPerSecond`, `CpuCount`, `CpuPercent`, `MemoryMB`, `Url`, `RabbitMqConnectionString` (an `amqp://` or `amqps://` URI, shown with its credentials masked), and the bases `NonEmptyString`, `NonNegativeInt` and `NonNegativeDouble`. `PostgresConnectionString` is this slice's own: an Npgsql connection string, shown with its password masked.

Each is built with a `Parse` that returns a `Result`; there is no other way in. `ToString()` gives the value, numbers in the invariant culture, so a value object reads the same in a message or a log line on any machine. `NonNegativeInt` and `NonNegativeDouble` compare but do no arithmetic: a difference of two counts can be negative, and the result would lose its type. A count moves on with its own operation that can't fail (`SampleCount.Next()`); anything else is computed on `.Value`, and parsed again if the result is a value object.

## Structure

The root holds what consumers use; the rest is grouped by concept.

| Path | Role |
|---|---|
| `ServiceDiscovery.cs`, `DatabaseCleaner.cs`, `QueueCleaner.cs` | Shells: the three public classes. Each reads from the outside world (the OS, PostgreSQL, the Management API), calls pure code, and returns a `Result`. |
| `ClearDatabaseError.cs` | Public data: why clearing a database failed. |
| `ServiceCollectionExtensions.cs` | `AddInfrastructure(…)`: detects the platform and parses the connection strings once, then registers the three classes. |
| `ProcessFinding/` | `ListeningProcessQuery` (pure union: the command for each platform and how to read its output), `SupportedPlatform` (union: Linux or Windows, detected once by `AddInfrastructure`), `CommandOutput` (record). |
| `Database/` | `TruncateStatement` (pure: the table query, and the `TRUNCATE` with each name safely quoted). |
| `Queues/` | `ManagementApi` (pure: the API's address, credentials and vhost from the connection string, and its URLs), `PurgeSummary` (pure: the result of purging every queue), `QueuePurge` and `QueueInfo` (records). |
| `Text/` | `ControlCharacters.Clean` (pure): text from outside the tester (a process's name, a file someone edited) on one line, each run of control characters a space. Used by ProcessMonitoring's `ServiceName` and Reporting's loader. |
| `Polling/` | `Retry` (runs an attempt until it succeeds, a fixed number of times, waiting between attempts) and the lazy async operators it is built from. |
| `ValueObjects/` | See above. |

The pure code is unit-tested in `PerformanceTester.Infrastructure.Tests`, whose folders mirror these. Integration tests (`PerformanceTester.Infrastructure.IntegrationTests`) run against Testcontainers PostgreSQL and RabbitMQ, and a TCP listener the test opens.
