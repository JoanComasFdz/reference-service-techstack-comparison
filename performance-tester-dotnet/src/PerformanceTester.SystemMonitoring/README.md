# PerformanceTester.SystemMonitoring

Samples the whole system's CPU and memory usage while a run is measured, from the event test to the end of the write API test: the machine's background load, next to the service's own (ProcessMonitoring) and the containers' (DockerMonitoring). It also detects the machine itself (operating system, CPU, RAM, disks) for the report.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/SystemMonitoring/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of SystemMonitoring, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/SystemMonitoring/) of where the metrics come from, the sampling loop, the CPU formula and the parsers. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
services.AddSystemMonitoring();               // or AddSystemMonitoring(samplingInterval), default 500 ms

var monitor = provider.GetRequiredService<SystemMonitor>();
var started = await monitor.StartAsync(progress => { /* SystemMonitorProgress */ }, ct);
// Result<Recording<IReadOnlyList<SystemMetrics>>, string>: the running recording once the first sample is
// collected; a failure, with the reason, when the system couldn't be read

var recording = started.OrThrow();
// ... the measured work ...
var metrics = await recording.StopAsync();    // IReadOnlyList<SystemMetrics>, oldest first

var detector = provider.GetRequiredService<IMachineDetector>();
var machine = await detector.GetMachineAsync(); // Machine: always a description, detected once
```

- `monitor.CpuCount` and `monitor.IsWsl2` describe the machine for the report.
- Each `StartAsync` starts a new `Recording<T>` (Infrastructure). It fails, with the reason, when the system can't be read before the first sample; cancelling `ct` before then throws `OperationCanceledException`.
- The interval is a `SamplingInterval` (`SamplingInterval.Parse(timeSpan)`, or `SamplingInterval.Default`, 500 ms).
- `AddSystemMonitoring` throws `PlatformNotSupportedException` on anything but Linux or Windows.
- `GetMachineAsync` always returns a description: a part it can't detect is unknown (`Undetected`).

## Where the metrics come from

Decided once, when the slice is first resolved. WSL1 or WSL2 comes from `/proc/version` and `/run/WSL` (`WslKernel`); the machine detector uses the same answer.

| Where the tester runs | Source |
|---|---|
| In a container (Docker's marker file, `DEVCONTAINER=true`, or a container runtime in `/proc/1/cgroup`) | `/proc`: the container's view, which is what runs the services |
| On Windows | PowerShell queries of the Windows host |
| In WSL2, with PowerShell reachable (WSL1 reads `/proc`, which shows the Windows host there) | PowerShell queries of the Windows host: WSL's `/proc` only sees its own virtual machine |
| On Linux (or WSL2 without PowerShell) | `/proc` |

- **`/proc`:** CPU is the share of non-idle time between two readings of `/proc/stat` (idle and iowait count as idle; 100 % is every core busy). Memory is `MemTotal − MemAvailable` from `/proc/meminfo`.
- **Windows host:** CPU is `Win32_Processor.LoadPercentage` averaged over the processors. Memory is `TotalVisibleMemorySize − FreePhysicalMemory`. One PowerShell process runs for as long as the monitoring (`PowerShellSession`, started on the first read): each read writes a line to it and it prints one sample, `loads|total,free`, within 15 s. Starting `powershell.exe` for every sample would cost the host CPU the run measures. When it fails or doesn't answer in time, it is stopped, that read is skipped as for any failed read, and the next read starts a new one.

## The machine

`IMachineDetector` describes the machine (`Machine`: the operating system, `MachineCpu`, `MachineRam`, the `MachineDisk`s); Orchestration copies it into the report. It has two implementations, so it is the slice's one interface, and `AddSystemMonitoring` picks one:

- **`LinuxMachineDetector`** reads `/etc/os-release`, `/proc/cpuinfo`, `/proc/meminfo` and `lsblk`. Under WSL2 the RAM and the disks are the Windows host's, asked of PowerShell, and the `Machine` says where each was read (`RamSource`, `DisksSource`).
- **`WindowsMachineDetector`** asks WMI (compiled in only on Windows) and PowerShell's `Get-PhysicalDisk`.

A read or command that fails is logged as a warning and the detector falls back; with nothing left the part is unknown. The machine is detected at the first call and shared after it. Its text is cleaned where it enters (`ControlCharacters.Clean`); listed disks are whole disks of at least 500 GiB.

## Sampling

A state machine (`Sampling/Sampler`): `Starting` reads the CPU baseline, then `Sampling` reads and records a sample at each tick, until the recording stops (no final sample). A read that fails is skipped and logged, and the next one covers the longer interval. Three failed reads in a row (`FailedReads.Limit`) stop monitoring: before the first sample `StartAsync` fails; after it the series ends there, progress reports `Failed`, and the run goes on with a `[WARN]` that its system figures cover part of it.

## Progress


`SystemMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected` (once, before its `SampleCollected`), `SampleCollected` for every sample, `Failed` (reason), and `MonitoringStopped` (always last).

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `SystemMonitor` (registered by `AddSystemMonitoring()`), `IMachineDetector`, and their data (`SystemMetrics`, `SystemMonitorProgress`, `Machine` and its parts). |
| `Platform/` | `PlatformDetection` (a static shell, run once when the slice is first resolved): the container, the WSL version, PowerShell, and so the source. |
| `Reading/` | Pure parsers of `/proc` and of the PowerShell output; `PowerShellSession`, the one PowerShell process the Windows host is read through. |
| `Sampling/` | The sampler's state machine (pure) and the CPU formula. |
| `Linux/`, `Windows/` | The two machine detectors (shells) and the pure parsers of what they read. |
| `Hardware/` | Pure rules both Windows paths share: which disks are listed and how, the memory a list of modules makes. |
| `ValueObjects/` | `MemoryPercent`; the sample count, interval, CPU count and percent, and memory come from Infrastructure. |

The pure code is unit-tested in `PerformanceTester.SystemMonitoring.Tests`; the integration tests read the real system, detect the machine they run on, and run `PowerShellSession` against `pwsh` when it is installed.
