# PerformanceTester.ProcessMonitoring

Samples the CPU, memory and thread count of the service under test while the event test runs.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/ProcessMonitoring/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of ProcessMonitoring, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/ProcessMonitoring/) of the lifecycle, one sampling tick, the CPU formula and the service-name rules. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddProcessMonitoring(); // or AddProcessMonitoring(samplingInterval), default 500 ms
var host = builder.Build();
await host.StartAsync();                     // ProcessMonitor starts and waits for a process ID

var monitor = host.Services.GetRequiredService<ProcessMonitor>();
await monitor.StartMonitoringAsync(processId, progress => { /* ProcessMonitorProgress */ }, ct);
// returns once the first sample is collected (or monitoring ended without one)

await host.StopAsync();                      // sampling stops
var metrics = monitor.GetMetrics();          // IReadOnlyCollection<ProcessMetrics>, oldest first
```

A second call to `StartMonitoringAsync` is ignored. Monitoring also stops when the process exits, or when the process cannot be read at the start (for example, access denied). A read that fails later is logged and skipped.

## Progress

`ProcessMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected`, `SampleCollected` (every sample, the first included), `ProcessNotFound`, `ProcessExited`, and `MonitoringStopped` (always last).

## Metrics

`ProcessMetrics`: timestamp (UTC), process ID, service name, CPU %, memory (working set, MB), thread count.

- **CPU %** is the CPU time the process used divided by the wall-clock time between two samples, times 100. It is not divided by the core count: 100% is one full core, 400% all of a four-core machine (as in Python psutil). It is clamped to 0 … cores × 100.
- **Memory** is the working set: the resident memory, on Linux (`/proc`) and macOS (the Mach task information) alike.
- **Service name** comes from the command line (`/proc/<pid>/cmdline` on Linux; on macOS, which has no `/proc`, `ps -ww -o args=`, split at whitespace, so an argument holding a space comes back as several): the JAR or main class for `java`, the DLL for `dotnet`, the script for `python`, `node` and `bun`, and the executable name otherwise. Without a match it is the name the operating system reports.

## Structure

| Path | Role |
|---|---|
| `ProcessMonitor.cs` | Shell: the hosted service. Waits for the request, opens the process, then runs the sampling loop: observe what the state calls for, call `Sampler.Decide`, carry out the actions it returns. |
| `ProcessMetrics.cs`, `ProcessMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `ServiceCollectionExtensions.cs` | `AddProcessMonitoring()` and `AddProcessMonitoring(SamplingInterval)`. |
| `Sampling/` | The sampler state machine. `Sampler.cs` and `CpuUsage.cs` are pure (`Sampler.Decide` holds the loop's whole decision table); `SamplerState`, `Observation`, `SamplerStep` and `SamplerAction` are its unions; `CpuSample`, `SamplingTarget` and `MonitoringRequest` are records. |
| `CommandLines/` | `PsArguments` (pure): the `ps` command that prints a process's command line on macOS, and how to read what it prints. |
| `ValueObjects/` | `SampleCount`, `SamplingInterval`, `ThreadCount`, and `ServiceName`, whose static `FromCommandLine` (pure) finds the service name in a command line. A service name is always one line: Linux allows line breaks in a file name, so `Parse` and `FromCommandLine` turn each run of control characters into a space (`ControlCharacters.Clean`, in Infrastructure); a name of nothing but control characters is `ServiceName.Unknown`. `CpuPercent`, `MemoryMB` and `CpuCount` come from `PerformanceTester.Infrastructure`, shared with other slices. |

The pure functions are unit-tested in `PerformanceTester.ProcessMonitoring.Tests`. Integration tests (`PerformanceTester.ProcessMonitoring.IntegrationTests`) monitor the test process itself.
