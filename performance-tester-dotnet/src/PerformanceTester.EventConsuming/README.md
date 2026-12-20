# PerformanceTester.EventConsuming

Consumes the events the service under test publishes after processing each one (`instrumentstatus.kpi.updated`), counts them, and measures their throughput. The event test publishes N events and waits here until the service has processed all N.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/EventConsuming/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of EventConsuming, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/EventConsuming/) of the tracking (with the inactivity timeout), the throughput window and the progress events. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddEventConsuming(rabbitMqConnectionString); // a RabbitMqConnectionString; optional 2nd: the queue name (default EventConsumer.DefaultQueueName, "performancetesterdotnet")
var host = builder.Build();
await host.StartAsync();               // EventConsumer connects and binds its queue before this returns

var consumer = host.Services.GetRequiredService<EventConsumer>();
var tracked = await consumer.TrackEventsAsync(count, inactivityTimeout, progress => { /* EventConsumerProgress */ }, ct);
// Result<Unit, string>: success when count events arrived; a failure when none arrived for inactivityTimeout

await host.StopAsync();                // disconnects, and samples the last partial window
var samples = consumer.GetThroughputSamples();   // IReadOnlyCollection<EventThroughputSample>, oldest first
consumer.ClearSamples();               // e.g. to drop the warmup's before the measured test
```

- `AddEventConsuming` throws `ArgumentException` for a connection string that isn't an `amqp://` or `amqps://` URI, or an empty queue name.
- `host.StartAsync` throws when RabbitMQ can't be reached: the consumer connects there, so the queue is bound before anyone publishes.
- `TrackEventsAsync` throws `ArgumentOutOfRangeException` for a negative timeout (a bug in the caller) and `OperationCanceledException` when its token is cancelled. One tracking call at a time.

## Tracking

- **Inactivity timeout:** the timeout counts from the last event, not from the start, so a slow service that keeps making progress isn't cut off. The consumer checks every second. The failure says how many arrived: `Inactivity timeout expired: No events received for 10s (received 3/10)`.
- **Only new events count:** events that arrived before the call only feed the throughput samples taken before it.
- **No events expected:** tracking 0 events succeeds at once.

## Throughput

Every event received counts into the current window. When a window has lasted 500 ms or more, the next event closes it into an `EventThroughputSample`: timestamp, events per second over the window, and the total so far. The last, partial window is sampled when the target is reached and when the host stops, so even a run shorter than 500 ms has a sample. When that window is shorter than 500 ms and an earlier sample exists, it joins that sample's window: one sample over both replaces it, so a burst delivered within a millisecond can't set the peak. Each window starts at the previous sample, so the samples cover the run without gaps.

Each `TrackEventsAsync` call starts a new window and a new total. Without that, the first sample of the measured test would close a window that opened at the end of the warmup, and report one event over the idle seconds between them (about 0.1 events/s).

## Progress

`EventConsumerProgress` is a Dunet union: `TrackingStarted` (expected, timeout), `EventReceived` (received, expected) for every event, `TargetReached` (received), and `TimedOut` (received, expected).

## Structure

| Path | Role |
|---|---|
| `EventConsumer.cs` | Shell: the hosted service. Connects on start, receives events on RabbitMQ's callback, and moves the throughput window and the tracking session on with pure calls, under a lock. Keeps the samples. Its constants `DefaultQueueName` and `EventType` (`instrumentstatus.kpi.updated`) are what the test report records. |
| `EventConsumerProgress.cs`, `EventThroughputSample.cs` | Public data: the progress events, and one throughput sample. |
| `ServiceCollectionExtensions.cs` | `AddEventConsuming(connectionString, queueName)`. |
| `Tracking/` | `TrackingSession` (pure: the session, and what each start, event or check decides), `TrackingStep` (union: waiting, reached, timed out), `ActiveTracking` and `TrackingDecision` (records the shell keeps and passes). |
| `Throughput/` | `ThroughputWindow` (pure: when a sample is due, and its rate), `ThroughputStep` (record). |
| `RabbitMq/` | `Subscription` (exchange, routing key, prefetch), `ConsumerConnection` (record: the connection and its channel). |
| `ValueObjects/` | `QueueName`. `RabbitMqConnectionString` and `EventCount` come from `PerformanceTester.Infrastructure`. |

The pure code is unit-tested in `PerformanceTester.EventConsuming.Tests`. Integration tests (`PerformanceTester.EventConsuming.IntegrationTests`) consume from a Testcontainers RabbitMQ, publishing with the production EventPublisher.
