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

| Folder | Role |
|---|---|
| (root) | The public API: `EventPublisher` (registered by `AddEventPublishing(...)`), the `PublisherConnection` it hands over, which publishes, and `PublishMetrics`. |
| `CloudEvents/` | Pure: building and serializing the event, the devices and status changes to pick from. |
| `Metrics/` | Pure: the throughput of a run. |
| `RabbitMq/` | The exchange and routing key, and which broker errors are expected. The connection owner (`ChannelConnection`) and the exchange name come from Infrastructure. |

The pure code is unit-tested in `PerformanceTester.EventPublishing.Tests`; the integration tests publish to a Testcontainers RabbitMQ. The slice has no value objects of its own: the connection string, event count and rate come from Infrastructure.
