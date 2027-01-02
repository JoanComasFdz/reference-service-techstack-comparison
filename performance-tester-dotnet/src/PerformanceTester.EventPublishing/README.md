# PerformanceTester.EventPublishing

Publishes events to RabbitMQ as fast as the broker accepts them: the ones the service under test consumes during the event test. What they look like, their exchange, routing key and body, is the caller's (Orchestration takes it from the service's profile); for the reference services they are `instrument.status.changed` CloudEvents.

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
var connected = await publisher.ConnectAsync(exchange, ct);              // an ExchangeName; Result<PublisherConnection, string>
// then, on the connection:
var message = new EventMessage(routingKey, bodyTemplate);               // a RoutingKey and a PayloadTemplate
var published = await connection.PublishEventsAsync(count, message, ct); // Result<PublishMetrics, string>
await connection.DisposeAsync();
```

- `AddEventPublishing` throws `ArgumentException` when the connection string is empty or not an `amqp://` or `amqps://` URI: the host can't run without one.
- `ConnectAsync` returns the open connection, or a failure when the broker can't be reached, refuses the credentials, or closes the connection. Each call opens a new connection, which its caller owns and disposes.
- Publishing needs a connection, so it can't be called before connecting: there is no "not connected" case. `PublishEventsAsync` returns a failure when the connection closes while publishing, and throws `OperationCanceledException` when its token is cancelled.
- `DisposeAsync` closes the channel and the connection; one the broker already closed is logged, not thrown.

## The events

- Each body is the message's `PayloadTemplate` (Infrastructure), rendered for the event's place in the run: `{{seq}}` is its number from 0, `{{id}}` a new GUID, `{{now}}` the time (ISO 8601, UTC), `{{pick:a,b}}` and `{{cycle:n}}` pick by the number. So every `PublishEventsAsync` call publishes the same sequence: every service gets the same events, in the same order (only `id` and the times differ).
- Sent to the topic exchange the connection was opened for (durable, declared on connect, with the settings of Infrastructure's `TopicExchange`) with the message's routing key, as persistent messages with content type `application/json`.
- Publishes are pipelined: up to 100 are in flight before the publisher waits for them.
- The reference services' events, from Orchestration's built-in profile: CloudEvents v1.0, structured mode, `type` `instrument.status.changed`, with `data` holding `deviceId` (`DEVICE-001` to `DEVICE-999` in turn), `previousStatus` and `currentStatus` (the six changes between `IDLE`, `RUNNING` and `ERROR` in turn) and `timestamp`, on the exchange `referenceservice.comparison`.

## Metrics

`PublishMetrics`: the event count, the time taken, and events per second (0 when no time elapsed).

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `EventPublisher` (registered by `AddEventPublishing(...)`), the `PublisherConnection` it hands over, which publishes, the `EventMessage` it publishes, and `PublishMetrics`. |
| `Metrics/` | Pure: the throughput of a run. |
| `RabbitMq/` | Which broker errors are expected. The connection owner (`ChannelConnection`) and the exchange settings (`TopicExchange`) come from Infrastructure. |

The pure code is unit-tested in `PerformanceTester.EventPublishing.Tests`; the integration tests publish to a Testcontainers RabbitMQ. The slice has no value objects of its own: the connection string, exchange name, routing key, event count and rate come from Infrastructure, and so does the body template.
