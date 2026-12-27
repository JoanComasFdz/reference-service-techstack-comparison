# PerformanceTester.SystemMonitoring

Samples the whole system's CPU and memory usage while the event test runs: the machine's background load, next to the service's own (ProcessMonitoring) and the containers' (DockerMonitoring). It also detects the machine itself (operating system, CPU, RAM, disks) for the report.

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

`monitor.CpuCount` and `monitor.IsWsl2` describe the machine for the report. Each `StartAsync` starts a new recording (`Recording<T>`, from `PerformanceTester.Infrastructure`); cancelling `ct` while waiting for the first sample stops it and throws `OperationCanceledException`. The interval is a `SamplingInterval` (always positive): build one with `SamplingInterval.Parse(timeSpan)`, or use `SamplingInterval.Default`. `AddSystemMonitoring` throws `PlatformNotSupportedException` on anything but Linux or Windows.

## Where the metrics come from

Decided once, when the slice is registered. WSL1 or WSL2 comes from `/proc/version` and `/run/WSL` (`WslKernel`); the machine detector uses the same answer.

| Where the tester runs | Source |
|---|---|
| In a container (Docker's marker file, `DEVCONTAINER=true`, or a container runtime in `/proc/1/cgroup`) | `/proc`: the container's view, which is what runs the services |
| On Windows | PowerShell queries of the Windows host |
| In WSL2, with PowerShell reachable (WSL1 reads `/proc`, which shows the Windows host there) | PowerShell queries of the Windows host: WSL's `/proc` only sees its own virtual machine |
| On Linux (or WSL2 without PowerShell) | `/proc` |

- **`/proc`:** CPU is the share of non-idle time between two readings of `/proc/stat` (idle and iowait count as idle; 100 % is every core busy). Memory is `MemTotal − MemAvailable` from `/proc/meminfo`.
- **Windows host:** CPU is `Win32_Processor.LoadPercentage` averaged over the processors. Memory is `TotalVisibleMemorySize − FreePhysicalMemory`. One PowerShell process runs for as long as the monitoring (`PowerShellSession`, started on the first read): each read writes a line to it and it prints one sample, `loads|total,free`, within 15 s. Starting `powershell.exe` for every sample would cost the host CPU the run measures. When it fails or doesn't answer in time, it is stopped, that read is skipped as for any failed read, and the next read starts a new one.

## The machine

`IMachineDetector` describes the machine a run was measured on (`Machine`: the operating system, `MachineCpu`, `MachineRam`, the `MachineDisk`s); Orchestration copies it into the report's `SystemInfo`. It is the slice's one interface, because there are two implementations, and `AddSystemMonitoring` picks one, once:

- **`LinuxMachineDetector`** reads `/etc/os-release` (the distribution's name), `/proc/cpuinfo` and `/proc/meminfo` (`ProcMeminfo.ParseRam`, the parser the sampler uses), and runs `lsblk`; the WSL version is the one `PlatformDetection` found. Under WSL2 the RAM and the disks are the Windows host's, asked of PowerShell (`Win32_PhysicalMemory`, `Get-PhysicalDisk`), because WSL only sees its virtual machine; when PowerShell can't tell, they come from `/proc/meminfo` and `lsblk`. The `Machine` says where each was read (`RamSource`, `DisksSource`: `HardwareSource.ThisMachine`, `WindowsHost` or `Wsl`), so the report can say when they are WSL's.
- **`WindowsMachineDetector`** asks WMI for the CPU and RAM (`Win32_Processor`, `Win32_PhysicalMemory`) and PowerShell's `Get-PhysicalDisk` for the disks, or WMI's `Win32_DiskDrive` when PowerShell can't tell. WMI is only compiled in when the project is built on Windows.

The detectors are shells: they read files and run commands (through Infrastructure's `CommandRunner`, with a time limit), and pure parsers (`ProcCpuinfo`, `ProcMeminfo`, `OsRelease`, `Lsblk`, `PhysicalDisks`, `PhysicalMemory`, `WmiHardware`) decide what the text says. A read or a command that fails is a `Result` failure with the reason (not there, not readable, not installed, timed out, exited with an error): the detector logs it as a warning and falls back, and with nothing left the part is unknown (`Undetected`: "Unknown CPU", no RAM, no disks). So `GetMachineAsync` always returns a description; it is detected at the first call and shared by every later one. Numbers are read and written in the invariant culture, and the text the machine reports (the CPU's model, the distribution, a disk's name, the manufacturer) is cleaned where it enters with `ControlCharacters.Clean`, so it stays on one line; listed disks are whole disks of at least 500 GiB (not virtual ones on Windows), their size written as "931.5G" or "1.9T".

`PlatformDetection` is a `static` class that reads files, the environment and PowerShell: an exception to the project's rule that a static class is pure. It runs once, when `DetectedPlatform` is first resolved, and a class around it would add only wiring.

## Sampling

The loop is a state machine. `Starting` reads the system at once, for the CPU baseline. `Sampling` waits for each tick, then reads and records a sample. When the recording stops, the tick is cancelled and the loop stops: there is no final sample, because a read right after the last one measures almost no time, and the reports only use the samples inside the test. If the system can't be read (a file, a query, a timeout), that read is skipped and logged: the state keeps its CPU baseline, so the next read that works covers the longer interval, as in the process sampler. A blip doesn't stop monitoring, and Orchestration's 5 s gap rule still flags a real hole in the series. Three failed reads in a row (`FailedReads.Limit`) stop monitoring. Before the first sample, the caller waiting in `StartAsync` then gets the reason as a failure, and Orchestration stops the run, which can't be measured without system metrics; the sampler doesn't log it, since Orchestration logs the failed run. After it, the series ends there, the sampler logs it as an error and the progress reports `Failed`: the run still ends, its system figures cover part of it, and the `test` command shows a `[WARN]` saying so.

## Progress

`SystemMonitorProgress` is a Dunet union: `MonitoringRequested`, `FirstSampleCollected` (once, before its `SampleCollected`), `SampleCollected` for every sample, `Failed` (reason), and `MonitoringStopped` (always last).

## Structure

| Path | Role |
|---|---|
| `SystemMonitor.cs` | Shell: the public slice class. `StartAsync` starts a recording whose loop observes what the state calls for (read `/proc`, or ask the PowerShell session), calls `Sampler.Decide` and carries out the actions; it keeps its samples and returns them when the recording stops. |
| `SystemMonitorLogs.cs` | The log events of `SystemMonitor`: one `[LoggerMessage]` extension method on `ILogger` per event. |
| `SystemMetrics.cs`, `SystemMonitorProgress.cs` | Public data: one sample, and the progress events. |
| `IMachineDetector.cs`, `Machine.cs`, `MachineCpu.cs`, `MachineRam.cs`, `MachineDisk.cs`, `HardwareSource.cs` | The detector's interface and the machine it describes, with where its RAM and disks were read (public data). |
| `ServiceCollectionExtensions.cs` | `AddSystemMonitoring()` and `AddSystemMonitoring(SamplingInterval)`: registers `DetectedPlatform` (from `PlatformDetection`, run on first resolve), `SystemMonitor` and the platform's `IMachineDetector`. |
| `Platform/` | `PlatformDetection` (shell, once, when `SystemMonitor` or `IMachineDetector` is first resolved, not at registration: detects the container and the WSL version, finds PowerShell with `CommandRunner`, chooses the source) and its result `DetectedPlatform`; `SystemSource` (union: `/proc` or the Windows host), `WslKernel` (pure: WSL1 or WSL2 from `/proc/version`), `PlatformSignals` (pure: what `/proc/1/cgroup` says). |
| `Reading/` | Pure parsers: `ProcStat` (CPU counters), `ProcMeminfo` (memory, and the machine's RAM), `WindowsQueries` (the PowerShell script and its output). Shell: `PowerShellSession`, the one PowerShell process the Windows host is read through. Records: `CpuCounters`, `MemoryUsage`; union `CpuReading` (counters or a load). |
| `Sampling/` | The sampler state machine. `Sampler` (pure: the whole decision table) and `CpuUsage` (pure: the CPU formula); `SamplerState`, `Observation`, `SamplerStep` and `SamplerAction` are its unions; `FailedReads` counts the failed reads in a row. |
| `Linux/` | `LinuxMachineDetector` (shell); `ProcCpuinfo`, `OsRelease`, `Lsblk`, `TextLines` (pure: what the files and `lsblk` say). |
| `Windows/` | `WindowsMachineDetector` (shell); `PhysicalDisks`, `PhysicalMemory`, `PowerShellJson`, `PowerShell`, `WmiHardware` (pure: the PowerShell queries and what their JSON says; what WMI says); `PhysicalDisk`, `WmiProcessor`, `WmiMemoryModule`, `WmiDiskDrive` (data). `System.Management` (WMI) is only referenced when the project is built on Windows. |
| `Hardware/` | `DiskSize`, `VirtualDisks`, `DiskType`, `MemoryType`, `MemoryModules`, `Undetected` (pure: which disks are listed and how, the disk and memory types, the RAM a list of modules makes, an undetected part); `MemoryModule` (data). Both Windows paths, WMI on Windows and PowerShell from WSL2, describe the RAM with `MemoryModules` and leave virtual disks out with `VirtualDisks`, so they can't drift apart. |
| `ValueObjects/` | `MemoryPercent`. `SampleCount`, `SamplingInterval`, `CpuCount`, `CpuPercent` and `MemoryMB` come from `PerformanceTester.Infrastructure`. |

The pure code is unit-tested in `PerformanceTester.SystemMonitoring.Tests`. Integration tests (`PerformanceTester.SystemMonitoring.IntegrationTests`) read the real system, detect the machine they run on, and run `PowerShellSession` against `pwsh` when it is installed.
