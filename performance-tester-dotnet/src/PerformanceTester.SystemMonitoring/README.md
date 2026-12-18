# PerformanceTester.SystemMonitoring

Samples the whole system's CPU and memory usage while the event test runs: the machine's background load, next to the service's own (ProcessMonitoring) and the containers' (DockerMonitoring).

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/SystemMonitoring/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of SystemMonitoring, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/SystemMonitoring/) of where the metrics come from, the sampling loop and its final samples, the CPU formula and the parsers. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddSystemMonitoring();        // or AddSystemMonitoring(samplingInterval), default 500 ms
var host = builder.Build();
await host.StartAsync();                      // SystemMonitor starts and waits for StartMonitoringAsync

var monitor = host.Services.GetRequiredService<SystemMonitor>();
var started = await monitor.StartMonitoringAsync(progress => { /* SystemMonitorProgress */ }, ct);
// Result<Unit, string>: success once the first sample is collected; a failure, with the reason, when the
// system couldn't be read

await host.StopAsync();                       // takes two final samples, then stops
var metrics = monitor.GetMetrics();           // IReadOnlyCollection<SystemMetrics>, oldest first
```

`monitor.CpuCount` and `monitor.IsWsl2` describe the machine for the report. A second call to `StartMonitoringAsync` is ignored. The interval is a `SamplingInterval` (always positive): build one with `SamplingInterval.Parse(timeSpan)`, or use `SamplingInterval.Default`.

## Where the metrics come from

Decided once, when the slice is registered:

| Where the tester runs | Source |
|---|---|
| In a container (Docker's marker file, `DEVCONTAINER=true`, or a container runtime in `/proc/1/cgroup`) | `/proc`: the container's view, which is what runs the services |
| On macOS | The Mach host statistics: macOS has no `/proc` |
| On Windows | PowerShell queries of the Windows host |
| In WSL2, with PowerShell reachable | PowerShell queries of the Windows host: WSL's `/proc` only sees its own virtual machine |
| On Linux (or WSL2 without PowerShell) | `/proc` |

- **`/proc`:** CPU is the share of non-idle time between two readings of `/proc/stat` (idle and iowait count as idle; 100 % is every core busy). Memory is `MemTotal − MemAvailable` from `/proc/meminfo`, as Python's psutil computes it.
- **Mach host statistics (macOS):** CPU is the share of non-idle ticks between two readings of `host_statistics(HOST_CPU_LOAD_INFO)` (user, system, idle and nice ticks; macOS has no iowait), as on Linux. Memory is `hw.memsize` (`sysctlbyname`) minus the free and inactive pages of `host_statistics64(HOST_VM_INFO64)`, as Python's psutil computes it on macOS. The calls go into libSystem (`Mach/MachHost.cs`) and return at once.
- **Windows host:** CPU is `Win32_Processor.LoadPercentage` averaged over the processors. Memory is `TotalVisibleMemorySize − FreePhysicalMemory`. The two queries run in parallel, with 10 s and 15 s timeouts.

## Sampling

The loop is a state machine. `Starting` reads the system at once, for the CPU baseline. `Sampling` waits for each tick, then reads and records a sample. When the host stops, `Finishing` reads two more samples, each with a fresh 15 s timeout, so the series ends with the other monitors'. If the system can't be read (a file, a query, a timeout), monitoring stops. Before the first sample, the caller waiting in `StartMonitoringAsync` gets the reason as a failure, and Orchestration stops the run, which can't be measured without system metrics. After it, the series ends there and the progress reports `Failed`.

## Progress

`SystemMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected` (once, before its `SampleCollected`), `SampleCollected` for every sample, `Failed` (reason), and `MonitoringStopped` (always last).

## Structure

| Path | Role |
|---|---|
| `SystemMonitor.cs` | Shell: the hosted service. Waits for the request, then runs the loop: observe what the state calls for (read `/proc`, read the Mach host statistics, or run the PowerShell queries), call `Sampler.Decide`, carry out the actions. |
| `SystemMetrics.cs`, `SystemMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `ServiceCollectionExtensions.cs` | `AddSystemMonitoring()` and `AddSystemMonitoring(SamplingInterval)`: asks `PlatformDetection` where to read, registers `SystemMonitor`. |
| `Platform/` | `PlatformDetection` (shell, at registration: detects the container and WSL2, finds PowerShell, chooses the source) and its result `DetectedPlatform`; `SystemSource` (union: `/proc`, the Windows host or the Mach host statistics), `PlatformSignals` (pure: what `/proc/version` and `/proc/1/cgroup` say). |
| `Mach/` | `MachHost` (shell): the libSystem calls that read the Mach host statistics on macOS. |
| `Reading/` | Pure parsers: `ProcStat` (CPU counters), `ProcMeminfo` (memory), `MachStatistics` (the CPU counters and the memory from the Mach host statistics), `WindowsQueries` (the commands and their output). Records: `CpuCounters`, `MemoryUsage`; union `CpuReading` (counters or a load). |
| `Sampling/` | The sampler state machine. `Sampler` (pure: the whole decision table) and `CpuUsage` (pure: the CPU formula); `SamplerState`, `Observation`, `SamplerStep` and `SamplerAction` are its unions. |
| `ValueObjects/` | `SampleCount`, `SamplingInterval`. `CpuCount` comes from `PerformanceTester.Infrastructure`. |

The pure code is unit-tested in `PerformanceTester.SystemMonitoring.Tests`. Integration tests (`PerformanceTester.SystemMonitoring.IntegrationTests`) read the real system.
