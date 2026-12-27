# PerformanceTester.ProcessMonitoring

Samples the CPU, memory and thread count of the service under test while a run is measured, from the event test to the end of the write API test.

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

| Folder | Role |
|---|---|
| (root) | The public API: `ProcessMonitor` (registered by `AddProcessMonitoring()`), and its data (`ProcessMetrics`, `ProcessMonitorProgress`). |
| `Sampling/` | The sampler's state machine (pure: `Sampler.Decide`) and the CPU formula. |
| `ValueObjects/` | `ThreadCount` and `ServiceName` (with `FromCommandLine`, pure; always one line). The sample count, interval, CPU and memory come from Infrastructure. |

The pure code is unit-tested in `PerformanceTester.ProcessMonitoring.Tests`; the integration tests monitor the test process itself.
