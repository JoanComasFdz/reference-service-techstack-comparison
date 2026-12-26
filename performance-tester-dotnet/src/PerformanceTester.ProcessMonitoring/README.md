# PerformanceTester.ProcessMonitoring

Samples the CPU, memory and thread count of the service under test while the event test runs.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/ProcessMonitoring/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of ProcessMonitoring, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/ProcessMonitoring/) of the lifecycle, one sampling tick, the CPU formula and the service-name rules. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
services.AddProcessMonitoring();             // or AddProcessMonitoring(samplingInterval), default 500 ms

var monitor = provider.GetRequiredService<ProcessMonitor>();
var started = await monitor.StartAsync(processId, progress => { /* ProcessMonitorProgress */ }, ct);
// Result<Recording<IReadOnlyList<ProcessMetrics>>, string>: the running recording once the first sample is
// collected; a failure when monitoring ended without one (process not found, exited, unreadable)

var recording = started.OrThrow();
// ... the measured work ...
var metrics = await recording.StopAsync();   // IReadOnlyList<ProcessMetrics>, oldest first

var cpuTime = monitor.ReadCpuTime(processId);
// Result<TimeSpan, string>: the CPU time the process has used so far, all cores together; a failure when it doesn't
// exist, exited or can't be read
```

A recording is one measured window: each `StartAsync` starts a new one, so there is no second start to guard against. Cancelling `ct` while waiting for the first sample stops the recording and throws `OperationCanceledException`. A recording also ends on its own when the process exits, or when the process cannot be read at the start (for example, access denied), and `StopAsync` then returns what it sampled until then. A read that fails later is logged and skipped. `Recording<T>` is the shared kernel's (`PerformanceTester.Infrastructure`); `await using` it to stop it when the work ends some other way.

`ReadCpuTime` reads the process's total CPU time once (`Process.TotalProcessorTime`, in steps of `ProcessMonitor.CpuTimeResolution`: 10 ms ticks on Linux, 15.625 ms on Windows by default), outside any recording. Each read can be a step behind, so a difference of two can be off by two steps; the CPU margins include them. Two reads around a piece of work give the CPU time it used, exactly: Orchestration reads it at the start and the end of each measured phase, for the CPU time per event, per read call and per write call. The samples' CPU % only estimates that, from windows of 500 ms that don't line up with the phases.

## Progress

`ProcessMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected`, `SampleCollected` (every sample, the first included), `ProcessNotFound`, `ProcessExited`, and `MonitoringStopped` (always last).

## Metrics

`ProcessMetrics`: timestamp (UTC), process ID, service name, CPU %, memory (working set, MB), thread count.

- **CPU %** is the CPU time the process used divided by the time that passed between two samples (read from `RunClock`, so a system clock step mid-run can't distort it), times 100. It is not divided by the core count: 100% is one full core, 400% all of a four-core machine. It is clamped to 0 … cores × 100.
- **Service name** comes from the command line (`/proc/<pid>/cmdline`): the JAR or main class for `java`, the DLL for `dotnet`, the script for `python`, `node` and `bun`, and the executable name otherwise. Without a match it is the name the operating system reports.

## Structure

| Path | Role |
|---|---|
| `ProcessMonitor.cs` | Shell: the public slice class. `StartAsync` starts a recording whose loop opens the process, then samples: observe what the state calls for, call `Sampler.Decide`, carry out the actions it returns. The loop keeps its samples and returns them when the recording stops. |
| `ProcessMonitorLogs.cs` | The log events of `ProcessMonitor`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `ProcessMetrics.cs`, `ProcessMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `ServiceCollectionExtensions.cs` | `AddProcessMonitoring()` and `AddProcessMonitoring(SamplingInterval)`. |
| `Sampling/` | The sampler state machine. `Sampler.cs` and `CpuUsage.cs` are pure (`Sampler.Decide` holds the loop's whole decision table); `SamplerState`, `Observation`, `SamplerStep` and `SamplerAction` are its unions; `CpuSample` and `SamplingTarget` are records. |
| `ValueObjects/` | `ThreadCount` and `ServiceName`, whose static `FromCommandLine` (pure) finds the service name in a command line. A service name is always one line: Linux allows line breaks in a file name, so `Parse` and `FromCommandLine` turn each run of control characters into a space (`ControlCharacters.Clean`, in Infrastructure); a name of nothing but control characters is `ServiceName.Unknown`. `SampleCount`, `SamplingInterval`, `CpuPercent`, `MemoryMB` and `CpuCount` come from `PerformanceTester.Infrastructure`, shared with other slices. |

The pure functions are unit-tested in `PerformanceTester.ProcessMonitoring.Tests`. Integration tests (`PerformanceTester.ProcessMonitoring.IntegrationTests`) monitor the test process itself.
