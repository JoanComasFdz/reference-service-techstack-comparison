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
builder.Services.AddDockerMonitoring(rabbitMq, postgres);
var host = builder.Build();
await host.StartAsync();                     // DockerMonitor starts and waits for StartMonitoringAsync

var monitor = host.Services.GetRequiredService<DockerMonitor>();
await monitor.WarmupAsync(ct);               // optional: the first Docker API call is slow (2–3 s)
var started = await monitor.StartMonitoringAsync(progress => { /* DockerMonitorProgress */ }, ct);
// Result<Unit, string>: success once every container has its first sample,
// failure naming each container that stopped without one

await host.StopAsync();                      // monitoring stops
var metrics = monitor.GetMetrics(rabbitMq);  // IReadOnlyCollection<DockerMetrics>, oldest first
```

A second call to `StartMonitoringAsync` is ignored and succeeds; a call after the host stopped fails at once. Each container is monitored independently: a container that is not found stops its own monitor (reported as `Failed`), not the other.

## Reconnecting

Docker pushes stats about once a second over a long-lived stream. When the stream fails or ends, the monitor:

1. forgets the cached container ID (the container may have been restarted with a new one);
2. waits a backoff: 1 s after a stream that was working, then doubling up to 30 s, plus a random jitter of up to 500 ms;
3. resolves the container again (falling back to the last known ID) and reconnects.

After 10 failed attempts in a row it gives up and reports `Failed`. The count starts again at 1 when a stream that was delivering stats drops.

## Progress

`DockerMonitorProgress` is a Dunet union, each case carrying the container name: `MonitoringRequested`, `Connecting` (attempt), `Connected`, `SampleCollected` (count), `Disconnected` (failures, retry in), `Failed` (reason), and `MonitoringCompleted` (sample count, when the host stops).

## Metrics

`DockerMetrics`: timestamp (UTC, when Docker took the reading), container ID, container name, CPU %, memory (MB).

- **CPU %** matches `docker stats`: (container CPU delta / system CPU delta) × online CPUs × 100, between the previous and the current reading Docker sends with each push. 100% is one full core. Online CPUs is `online_cpus`, or the length of `percpu_usage` when Docker leaves it out (older daemons on cgroup v1), as `docker stats` does.
- **Memory** matches `docker stats`: Docker's memory usage minus the inactive page cache (`inactive_file` on cgroup v2, `total_inactive_file` on cgroup v1), in MB. The raw usage counts file pages the kernel can drop, which grow with the data PostgreSQL and RabbitMQ write rather than with what they hold in memory.
- Docker's first push has no previous reading, so it is skipped, as is any push without memory usage or without a CPU count. A push with no CPU count would read 0 %, and a container measured as 0 % would win the CPU ranking.

## Structure

| Path | Role |
|---|---|
| `DockerMonitor.cs` | Shell: the hosted service. Waits for the request, then runs one `ContainerMonitor` per container. |
| `DockerMetrics.cs`, `DockerMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `ServiceCollectionExtensions.cs` | `AddDockerMonitoring(rabbitMq, postgres)`. |
| `Monitoring/` | The connection state machine. `ContainerMonitor.cs` is the shell for one container: observe what the state calls for, call `ConnectionDecider.Decide`, carry out the actions it returns. `ConnectionDecider` and `ReconnectPolicy` are pure (`Decide` holds the loop's whole decision table). `ConnectionState`, `MonitorStep` and `MonitorAction` are its unions; `Resolution`, `ConnectAttempt`, `StreamRead` and `ReconnectWait` are the observations, one per state. |
| `Stats/` | Docker access. `DockerStatsClient` wraps the Docker client and the container-ID cache; `DockerStats` (pure) turns a Docker push into `DockerMetrics`. |
| `ValueObjects/` | `ContainerId`, `RabbitMqContainerName`, `PostgresContainerName`, `AttemptCount`. `SampleCount`, `CpuPercent` and `MemoryMB` come from `PerformanceTester.Infrastructure`, shared with other slices. |

The pure functions are unit-tested in `PerformanceTester.DockerMonitoring.Tests`. Integration tests (`PerformanceTester.DockerMonitoring.IntegrationTests`) monitor the Testcontainers RabbitMQ and PostgreSQL containers.
