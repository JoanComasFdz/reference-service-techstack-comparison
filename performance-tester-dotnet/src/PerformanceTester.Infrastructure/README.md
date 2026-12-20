# PerformanceTester.Infrastructure

The shared kernel: what several slices use, and nothing that needs a package. Every slice may reference it; it references only `Functional`. It has no NuGet packages (`PerformanceTester.Architecture.Tests` checks that), so a slice that references it gets no database driver or messaging client with it. Finding the service, clearing its database and purging its queues is the [Setup](../PerformanceTester.Setup/README.md) slice.

## Usage

```csharp
var port = Port.Parse(8094).OrThrow();
var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost:5672").OrThrow(); // or .From(...)
var name = ControlCharacters.Clean(textFromOutside);

var commands = new CommandRunner();   // or inject it: a slice that uses it registers it with TryAddSingleton
var printed = await commands.RunAsync("lsblk", "-d -o NAME,ROTA", TimeSpan.FromSeconds(5), ct); // Result<string, string>
```

## What it holds

- **`ValueObjects/`**: the value objects used by several slices: `ProcessId`, `Port`, `DatabaseName`, `EventCount`, `EventsPerSecond`, `CpuCount`, `CpuPercent`, `MemoryMB`, `Url`, `RabbitMqConnectionString` (an `amqp://` or `amqps://` URI, shown with its credentials masked), `HostName`, `Username` and `Password` (the parts connection strings are built `From`, with every value escaped, so a `@` in a password stays in the password), `SampleCount` and `SamplingInterval` (the monitors'), and the bases `NonEmptyString`, `NonNegativeInt` and `NonNegativeDouble`. They follow the [value object rules](../../docs/coding-guidelines/project-rules.md#value-objects); `ToString()` writes numbers in the invariant culture. `NonNegativeInt` and `NonNegativeDouble` compare but do no arithmetic, because a difference of two counts can be negative: compute on `.Value` and parse the result again. `PostgresConnectionString` is in Setup, the only slice that connects to PostgreSQL.
- **`Commands/CommandRunner`** (shell, public): `RunAsync(fileName, arguments, timeout)` runs a short command and returns what it printed (`Result<string, string>`): a failure, with the reason, when it isn't installed, exits with an error (its standard error is in the reason), or runs past `timeout`, when it is stopped with its child processes. Every short command the tester runs goes through it: Setup's service discovery queries, and SystemMonitoring's PowerShell check and machine detection (`lsblk`, PowerShell). Long-lived processes (k6, the PowerShell sampling session) are run by their own slices.
- **`Messaging/`**: `ReferenceServiceExchange.Name`, the exchange the publisher sends to, the consumer listens on and the report names; `ChannelConnection<TConnection, TChannel>`, a broker connection and its channel, disposed together (generic, so the kernel needs no RabbitMQ package; EventPublishing and EventConsuming use it with `IConnection`, `IChannel`).
- **`Hosting/DeferredStart<TRequest>`**: the handshake of a hosted service that the host starts before it knows what to do (Process, Docker and System monitors). The service waits with `WaitAsync(stoppingToken)` (`None` when the host stops first); `Request(request, onAccepted)` hands it the request and returns a `DeferredStartOutcome`: `Accepted` for exactly one caller, `AlreadyRequested` for every later or concurrent one, `HostStopped` once the host stopped first. `onAccepted` runs before the service can see the request, so a `MonitoringRequested` report comes first.
- **`Time/RunClock.UtcNow`**: the tester's one clock for measurements, the wall time read once and moved forward by `Stopwatch`. Two readings are always the time that passed between them, even when the system clock is stepped mid-run (an NTP sync), and stay close enough to the wall time to label samples. The Orchestrator's phase times, the monitors' sample times (process CPU % is computed from them), the event consumer's throughput windows and the k6 runner read it; only labels (the CloudEvent `time`, the comparison's generation time) read the system clock. Unit-tested in `PerformanceTester.Infrastructure.Tests` (never goes back, stays near the wall clock).
- **`Text/ControlCharacters.Clean`** (pure): text from outside the tester (a process's name, a file someone edited) on one line, each run of control characters a space. Used by ProcessMonitoring's `ServiceName`, SystemMonitoring's machine detection, Reporting's loader and the CLI.

It has no `AddXxx()`: the value objects, `RunClock`, `ControlCharacters`, `Messaging/` and `DeferredStart` need no registration, and each slice that uses `CommandRunner` registers it with `TryAddSingleton`, so the slices share one.

The value objects and `ControlCharacters` are unit-tested in `PerformanceTester.Infrastructure.Tests`. `PerformanceTester.Infrastructure.IntegrationTests` runs real commands through `CommandRunner` (output, not installed, failing, timing out), without containers.
