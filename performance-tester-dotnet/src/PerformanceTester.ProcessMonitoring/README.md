# PerformanceTester.ProcessMonitoring

Samples the CPU, memory and thread count of the service under test while the event test runs.

For an animated walkthrough of the lifecycle, one sampling tick, the CPU formula and the service-name rules, open [how-it-works.html](how-it-works.html) in a browser.

## Usage

```csharp
builder.Services.AddProcessMonitoring(samplingInterval: TimeSpan.FromMilliseconds(500)); // 500 ms is the default
var host = builder.Build();
await host.StartAsync();                     // ProcessMonitor starts and waits for a process ID

var monitor = host.Services.GetRequiredService<ProcessMonitor>();
await monitor.StartMonitoringAsync(processId, progress => { /* ProcessMonitorProgress */ }, ct);
// returns once the first sample is collected (or monitoring ended without one)

await host.StopAsync();                      // sampling stops
var metrics = monitor.GetMetrics();          // IReadOnlyCollection<ProcessMetrics>, oldest first
```

A second call to `StartMonitoringAsync` is ignored. Monitoring also stops when the process exits.

## Progress

`ProcessMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected`, `SampleCollected` (every sample, the first included), `ProcessNotFound`, `ProcessExited`, and `MonitoringStopped` (always last).

## Metrics

`ProcessMetrics`: timestamp (UTC), process ID, service name, CPU %, memory (working set, MB), thread count.

- **CPU %** is the CPU time the process used divided by the wall-clock time between two samples, times 100. It is not divided by the core count: 100% is one full core, 400% all of a four-core machine (as in Python psutil). It is clamped to 0 … cores × 100.
- **Service name** comes from the command line (`/proc/<pid>/cmdline`): the JAR or main class for `java`, the DLL for `dotnet`, the script for `python`, `node` and `bun`, and the executable name otherwise. Without a match it is the name the operating system reports.

## Structure

| File | Role |
|---|---|
| `ProcessMonitor.cs` | Shell: the hosted service. Reads the process on every tick, calls the pure code, stores the sample and reports progress. |
| `CpuUsage.cs`, `Sampling.cs`, `ServiceName.cs` | Pure functions, unit-tested in `PerformanceTester.ProcessMonitoring.Tests`. |
| `ProcessMetrics.cs`, `ProcessMonitorProgress.cs`, `ProcessReading.cs`, `CpuSample.cs`, `MonitoringRequest.cs` | Data. |
| `ServiceCollectionExtensions.cs` | `AddProcessMonitoring()`. |

Integration tests (`PerformanceTester.ProcessMonitoring.IntegrationTests`) monitor the test process itself.
