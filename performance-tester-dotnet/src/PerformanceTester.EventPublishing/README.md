# PerformanceTester.EventPublishing

Publishes `instrument.status.changed` CloudEvents to RabbitMQ as fast as the broker accepts them. These are the events every reference service consumes during the event test.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/EventPublishing/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of EventPublishing, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/EventPublishing/) of the connection, one publish run with its pipelined batches, the event builder, the throughput formula and the connection-string masking. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddEventPublishing(rabbitMqConnectionString); // a RabbitMqConnectionString, parsed by the caller
var host = builder.Build();

var publisher = host.Services.GetRequiredService<EventPublisher>();
var connected = await publisher.ConnectAsync(ct);               // Result<PublisherConnection, string>
// then, on the connection:
var published = await connection.PublishEventsAsync(count, ct); // Result<PublishMetrics, string>
await connection.DisposeAsync();
```

- `AddEventPublishing` throws `ArgumentException` when the connection string is empty or not an `amqp://` or `amqps://` URI: the host can't run without one.
- `ConnectAsync` returns the open connection, or a failure when the broker can't be reached, refuses the credentials, or closes the connection. Each call opens a new connection, which its caller owns and disposes.
- Publishing needs a connection, so it can't be called before connecting: there is no "not connected" case. `PublishEventsAsync` returns a failure when the connection closes while publishing, and throws `OperationCanceledException` when its token is cancelled.
- `DisposeAsync` closes the channel and the connection; one the broker already closed is logged, not thrown.

## The events

- CloudEvents v1.0, structured mode, JSON: `type` `instrument.status.changed`, `source` `urn:uuid:dotnet-performance-tester`, a new GUID `id`, `time` now.
- `data`: `deviceId` (one of `DEVICE-001` to `DEVICE-999`), `previousStatus` and `currentStatus` (one of the six changes between `IDLE`, `RUNNING` and `ERROR`), and `timestamp` (ISO 8601, the same instant as `time`).
- The device and the status change are picked at random from a fixed seed, so every `PublishEventsAsync` call publishes the same sequence: every service gets the same events, in the same order (only `id` and `time` differ).
- Sent to the topic exchange `referenceservice.comparison` (durable, declared on connect) with routing key `instrument.status.changed`, as persistent messages.
- Publishes are pipelined: up to 100 are in flight before the publisher waits for them.

## Metrics

`PublishMetrics`: the event count, the time taken, and events per second (0 when no time elapsed).

## Structure

| Path | Role |
|---|---|
| `EventPublisher.cs` | Shell: opens a connection (`ConnectAsync`) and hands it over as a `PublisherConnection`. |
| `PublisherConnection.cs` | Shell: one open connection; publishes on it and closes it (`DisposeAsync`). Draws the device and status change (from a `Random` with a fixed seed, new for every call), the event ID and time, then hands them to the pure event builder. Its constant `EventType` (`instrument.status.changed`) is what the test report records. |
| `PublisherConnectionLogs.cs` | The log events of `PublisherConnection`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `PublishMetrics.cs` | Public data: how a publish run went. |
| `ServiceCollectionExtensions.cs` | `AddEventPublishing(connectionString)`. |
| `CloudEvents/` | `InstrumentStatusChangedEvent` (pure: builds and serializes the event), `StatusChanges` (the device count, `DEVICE-NNN` IDs, and the six status changes as string pairs to pick from). |
| `Metrics/` | `Throughput` (pure): the metrics for a count and an elapsed time. |
| `RabbitMq/` | `Exchange` (exchange name and routing key), `BrokerErrors` (pure: which exceptions mean the broker is unreachable or the connection closed), The connection-and-channel owner (`ChannelConnection`) and the exchange name (`ReferenceServiceExchange`, which `Exchange.Name` uses) come from `PerformanceTester.Infrastructure`, shared with EventConsuming. |
| (value objects) | None of its own: `RabbitMqConnectionString` (an `amqp://` or `amqps://` URI, masked when shown), `EventCount` and `EventsPerSecond` come from `PerformanceTester.Infrastructure`, shared with other slices. |

The pure functions and the value objects are unit-tested in `PerformanceTester.EventPublishing.Tests`. Integration tests (`PerformanceTester.EventPublishing.IntegrationTests`) publish to a Testcontainers RabbitMQ.
