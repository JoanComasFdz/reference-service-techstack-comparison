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
var consumer = builder.Build().Services.GetRequiredService<EventConsumer>();
var connected = await consumer.ConnectAsync(ct);   // Result<Unit, string>: connected, queue bound, consuming; or why not
var tracked = await consumer.TrackEventsAsync(count, inactivityTimeout, progress => { /* EventConsumerProgress */ }, ct);
// Result<IReadOnlyList<EventThroughputSample>, string>: the call's throughput samples, oldest first, when count
// events arrived; a failure when none arrived for inactivityTimeout

await consumer.DisconnectAsync();      // safe when not connected; it can connect again after
```

- `AddEventConsuming` throws `ArgumentException` for a connection string that isn't an `amqp://` or `amqps://` URI, or an empty queue name.
- `ConnectAsync` fails (`RabbitMQ can't be reached: …`) when RabbitMQ can't be reached, and does nothing when already connected. It binds the queue before it returns, so call it before anyone publishes. One caller connects and disconnects it.
- `TrackEventsAsync` takes the shared kernel's `InactivityTimeout` (parsed from `30s`, `2m`, …, so never negative) and throws `OperationCanceledException` when its token is cancelled. One tracking call at a time.

## Tracking

- **One loop on a fixed timer:** RabbitMQ's callback only counts the event (`Interlocked.Increment`) and records when it arrived. While `TrackEventsAsync` runs, a `PeriodicTimer` ticks every 500 ms; at each tick the loop reads the count and the last event's time and calls the pure `EventTracking.Decide`, which says Waiting (sampling the throughput when due), Reached or TimedOut. The callback also wakes the loop when the count reaches the target, so the call returns with the last event, not at the next tick: the event test's duration and the warmup's batch times are measured around this call.
- **Inactivity timeout:** the timeout counts from the last event, not from the start, so a slow service that keeps making progress isn't cut off. It is checked at every tick. The failure says how many arrived: `Inactivity timeout expired: No events received for 10s (received 3/10)`.
- **Only new events count:** events that arrived before the call, or between calls, count towards nothing.
- **No events expected:** tracking 0 events succeeds at once.

## Throughput

Each `TrackEventsAsync` call samples its own events from its own start. A window starts at the last sample (or at the start of the call) and is closed into an `EventThroughputSample` at the first tick at least 500 ms after it started that has new events: timestamp, events per second over the window, and the total since the call started. A window with no events keeps growing. The last, partial window is sampled when the target is reached, so even a run shorter than 500 ms has a sample. When that window is shorter than 500 ms and an earlier sample exists, it joins that sample's window: one sample over both replaces it, so a burst delivered within a millisecond can't set the peak. Each window starts at the previous sample, so the samples cover the run without gaps.

The call returns its own samples when it reaches the target; the consumer keeps none, so one call's samples can't leak into another's. Starting from the call matters: otherwise the first sample of the measured test would close a window that opened at the end of the warmup, and report one event over the idle seconds between them (about 0.1 events/s).

## Progress

`EventConsumerProgress` is a Dunet union: `TrackingStarted` (expected, timeout), `EventReceived` (received, expected) at each tick where the count grew, and once more with the final count, `TargetReached` (received), and `TimedOut` (received, expected).

## Structure

| Path | Role |
|---|---|
| `EventConsumer.cs` | Shell: `ConnectAsync` / `DisconnectAsync`, counts events on RabbitMQ's callback (no lock: `Interlocked`), and runs the tracking loop on a 500 ms `PeriodicTimer`. Keeps the samples. Its constants `DefaultQueueName` and `EventType` (`instrumentstatus.kpi.updated`) are what the test report records. |
| `EventConsumerLogs.cs` | The log events of `EventConsumer`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `EventConsumerProgress.cs`, `EventThroughputSample.cs` | Public data: the progress events, and one throughput sample. |
| `ServiceCollectionExtensions.cs` | `AddEventConsuming(connectionString, queueName)`. |
| `Tracking/` | `EventTracking` (pure: the call, its samples, and what `Decide` decides at each tick), `Tick` (record: the count and the last event's time, read at a tick), `TrackingDecision` (union: waiting, reached, timed out), `TargetSignal` (wakes the loop at the target). |
| `RabbitMq/` | `Subscription` (routing key, prefetch), `BrokerErrors` (pure: which RabbitMQ.Client and network exceptions mean the connection closed, turned into failures; the same list as EventPublishing's, which it can't share). The exchange name (`ReferenceServiceExchange`) and the connection-and-channel owner (`ChannelConnection`) come from `PerformanceTester.Infrastructure`, shared with EventPublishing. |
| `ValueObjects/` | `QueueName`. `RabbitMqConnectionString` and `EventCount` come from `PerformanceTester.Infrastructure`. |

The pure code is unit-tested in `PerformanceTester.EventConsuming.Tests`. Integration tests (`PerformanceTester.EventConsuming.IntegrationTests`) consume from a Testcontainers RabbitMQ, publishing with the production EventPublisher.
