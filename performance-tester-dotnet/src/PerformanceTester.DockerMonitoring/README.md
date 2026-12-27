# PerformanceTester.DockerMonitoring

Collects the CPU and memory usage of the RabbitMQ and PostgreSQL containers while the event test runs, from the stats Docker pushes.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/DockerMonitoring/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of DockerMonitoring, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/DockerMonitoring/) of the lifecycle, the reconnect state machine, one step of the loop, the CPU formula and the backoff. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
var rabbitMq = RabbitMqContainerName.Parse("performancetest-rabbitmq").OrThrow();
var postgres = PostgresContainerName.Parse("performancetest-postgres").OrThrow();
services.AddDockerMonitoring(rabbitMq, postgres);

var monitor = provider.GetRequiredService<DockerMonitor>();
await monitor.WarmUpAsync(ct);               // optional: the first Docker API call is slow (2–3 s)
var started = await monitor.StartAsync(progress => { /* DockerMonitorProgress */ }, ct);
// Result<Recording<IReadOnlyList<DockerMetrics>>, string>: the running recording once every container has its
// first sample; a failure naming each container that stopped without one

var recording = started.OrThrow();
// ... the measured work ...
var metrics = await recording.StopAsync();   // IReadOnlyList<DockerMetrics>: every container's, each oldest first
var rabbitMqName = rabbitMq.ToContainerName();                              // ContainerName: any monitored container
var ofRabbitMq = metrics.Where(sample => sample.ContainerName == rabbitMqName);
```

Each `StartAsync` starts a new recording (`Recording<T>`, from `PerformanceTester.Infrastructure`); cancelling `ct` while waiting for the first samples stops it and throws `OperationCanceledException`. Each container is monitored independently: a container that is not found stops its own monitor (reported as `Failed`), not the other. A container is found by its exact name: Docker's `name` filter also lists containers whose name only contains it (`perftest-pg-exporter` for `perftest-pg`), so `DockerStatsClient` keeps the one whose name is exactly the one asked for.

## Reconnecting

Docker pushes stats about once a second over a long-lived stream. When the stream fails or ends, the monitor:

1. waits a backoff: 1 s after a stream that was working, then doubling up to 30 s;
2. resolves the container again by name, so a container restarted under a new ID is found;
3. reconnects to it. If the container isn't found, that counts as one more failed attempt, and the monitor waits again.

After 10 failed attempts in a row it gives up and reports `Failed`. Before its first sample that fails the start, with the reason, which the caller reports; after it, the monitor logs that it gave up (an error: the container's figures cover part of the run) and the `test` command shows a `[WARN]`. The count starts again at 1 when a stream that was delivering stats drops.

## Progress

`DockerMonitorProgress` is a Dunet union, each case carrying the container name: `MonitoringRequested`, `Connecting` (attempt), `Connected`, `SampleCollected` (count), `Disconnected` (failures, retry in), `Failed` (reason), and `MonitoringCompleted` (sample count, when the recording stops).

## Metrics

`DockerMetrics`: timestamp (UTC, when Docker took the reading), container ID, container name, CPU %, memory (MB).

- **CPU %** matches `docker stats`: (container CPU delta / system CPU delta) × online CPUs × 100, between the previous and the current reading Docker sends with each push. 100% is one full core. Online CPUs is `online_cpus`, or the length of `percpu_usage` when Docker leaves it out (older daemons on cgroup v1), as `docker stats` does.
- **Memory** matches `docker stats`: Docker's memory usage minus the inactive page cache (`inactive_file` on cgroup v2, `total_inactive_file` on cgroup v1), in MB. The raw usage counts file pages the kernel can drop, which grow with the data PostgreSQL and RabbitMQ write rather than with what they hold in memory.
- Docker's first push has no previous reading, so it is skipped, as is any push without memory usage or without a CPU count. A push with no CPU count would read 0 %, and a container measured as 0 % would win the CPU ranking.

## Structure

| Path | Role |
|---|---|
| `DockerMonitor.cs` | Shell: the public slice class. `StartAsync` starts a recording that runs one `ContainerMonitor` per container, and succeeds once each has its first sample. |
| `DockerMetrics.cs`, `DockerMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `ServiceCollectionExtensions.cs` | `AddDockerMonitoring(rabbitMq, postgres)`. |
| `Monitoring/` | The connection state machine. `ContainerMonitor.cs` is the shell for one container: observe what the state calls for, call `ConnectionDecisions.Decide`, carry out the actions it returns; it returns its samples when the recording stops. `ConnectionDecisions` and `ReconnectPolicy` are pure (`Decide` holds the loop's whole decision table). `ConnectionState`, `MonitorStep` and `MonitorAction` are its unions; `Resolution` (Starting, Reconnecting) and `StreamRead` (Connecting, Streaming) are the observations. `ContainerMonitorLogs.cs` holds its log events. |
| `Stats/` | Docker access. `DockerStatsClient` wraps the Docker client; `DockerStats` (pure) turns a Docker push into `DockerMetrics`. |
| `ValueObjects/` | `ContainerId`, `ContainerName` (any monitored container: what the monitor, its progress and `DockerMetrics` carry), `RabbitMqContainerName` and `PostgresContainerName` (their own types so the two can't be swapped; each has `ToContainerName()`), `AttemptCount`. `SampleCount`, `CpuPercent` and `MemoryMB` come from `PerformanceTester.Infrastructure`, shared with other slices. |

The pure functions are unit-tested in `PerformanceTester.DockerMonitoring.Tests`. Integration tests (`PerformanceTester.DockerMonitoring.IntegrationTests`) monitor the Testcontainers RabbitMQ and PostgreSQL containers.
