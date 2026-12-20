# PerformanceTester.Reporting

Turns a test run into files: the JSON report (a main file and seven series of samples), the PNG chart, and a Markdown comparison of several runs. It also detects the machine the test ran on.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Reporting, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/) of the report files, the chart, the comparison and the system information. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddReporting();   // the system info detector for this platform, ReportGenerator, TestReportLoader, ChartGenerator, ComparisonReportGenerator

var written = await reportGenerator.GenerateReportAsync(resultsFolder, testReport, ct);   // Result<Unit, string>
var chart = await chartGenerator.GenerateChartAsync(resultsFolder, testReport, ct);      // Result<FilePath, string>: the PNG's path
var loaded = await reportLoader.LoadFromFolderAsync(sourceFolder, ct);                    // Result<IReadOnlyList<TestReport>, string>
var toCompare = ReportsToCompare.Parse(reports);                                          // Result<ReportsToCompare, string>: fails when there is none; reportsToCompare is its success value
var compared = await comparisonGenerator.GenerateComparisonReportAsync(sourceFolder, reportsToCompare, ct); // Result<FilePath, string>: the .md's path
var machine = await systemInfoDetector.GetSystemInfoAsync();                              // SystemInfo: always a description, detected once
```

Orchestration builds the `TestReport` (`TestReportContent.Build`) from what the run measured. Writing fails, with the reason, when the folder or a file can't be written. Loading fails when a report's file is missing or isn't valid, or the folder can't be read; a folder without reports gives an empty list. `ReportsToCompare.Parse` fails on an empty list, so the comparison is never given none: the CLI reports "nothing to compare" where it reads the reports. Comparing fails when the file can't be written. `ResultsSourceFolder.Parse` checks that the folder exists. `AddReporting` throws `PlatformNotSupportedException` on anything but Linux or Windows.

## The report files

`ReportFiles.Write` (pure) turns a `TestReport` into eight files named `test-report-{yyyyMMdd_HHmmss}-{service}`:

| File | Holds |
|---|---|
| `….json` | The run: date, runtime, machine, phase timestamps, service, configuration, results (with `phase0_warmup`: the events and API calls the warmup made, how long each part took and whether it was steady; null in older reports; and, for each API test, `was_aborted` and `abort_reason`). Every result is written and read back as measured, only rounded, so the comparison of reports read back sees the warmup and an aborted API test. |
| `….events-throughput.json`, `….api-throughput.json`, `….write-api-throughput.json` | Throughput samples (events consumed, `GET /kpi` calls, `POST /instrument-status` calls), with average (the count over the time from the first sample to the last, so each window weighs by its length; the first window is left out, as its start isn't stored), peak, minimum (zeros left out), standard deviation, coefficient of variation and average response time. |
| `….resource-metrics.json` | The service's CPU, memory and threads. |
| `….system-metrics.json` | The machine's CPU and memory, its processor count, and whether it is WSL2. |
| `….rabbitmq-metrics.json`, `….postgres-metrics.json` | The containers' CPU and memory, with their name and short ID. |

The format matches the original Python tester's: snake_case names, two-space indentation, values rounded half to even (2 or 3 decimals), the main date as `yyyy-MM-dd HH:mm:ss`, and sample times as `yyyy-MM-ddTHH:mm:ss.ffffff` without a time zone. `sampling_interval_ms` is measured: the median time between a series' samples, in whole milliseconds (the interval the producer aims for when there are fewer than two samples). It shows when sampling ran slower than intended, like the Windows host's system metrics at about 2.5 s a sample. Dates are written the same way in every culture. The service's name is made safe for a file name (`ReportFileName`). `ReportFiles.Read` reads a report back from its main file and its supplementary files (the events and API throughput, process and system files are required; a missing container file means no container samples, and a missing write API file, as in reports from before the write test, means no write test: `Phase4WriteApi` and the phase 4 timestamps are null); `TestReportLoader` gives it the files' text. A report read back has its text cleaned (`ReportText.Clean`: each run of control characters becomes a space), so a file someone edited can't put a line break in a name.

## The chart

`ChartGenerator` draws the chart from the `TestReport`'s samples, in memory; it doesn't read the report's files. A report read back with `TestReportLoader` draws the same chart, so there is one path whether the report was just measured or comes from old results.

- **`ChartContent.Build`** (pure) decides what the chart shows. That's the title, and five stacked panels: throughput (events, API calls and write API calls per second), then CPU (left axis) and RAM (right axis) for the service, RabbitMQ, PostgreSQL and the machine. Each series has its legend (`Legends`: average, minimum, maximum, mode, and for throughput the standard deviation and coefficient of variation) and a dashed average line. Resource summaries, in the charts, the files and the comparison, cover only the measured window (`MeasuredWindow`: from the start of the event test to the end of the last API test, the write API test when there is one). The monitors also sample a few idle seconds before and after it, which are drawn but not averaged. There are also dotted lines where consuming, the API test and the write API test start and end, with a label for each. A series without a sample is left out; a resource panel keeps its two axes.
- **`PanelDrawing.Draw`** draws that content on new ScottPlot plots, and **`ChartImage.Encode`** stacks them into one PNG, 2400 px wide, in memory.
- **`ChartGenerator`** writes the PNG as `{report base name}.chart.png` and returns its path, or a failure when it can't be written.

## The comparison

`ComparisonReportGenerator` writes the Markdown comparison of several reports to their folder, as `test-report-{latest run's yyyyMMdd_HHmmss}-summary.md`. The CLI's `compare` command reads the reports with `TestReportLoader` first. The format is the original Python tester's (`compare_test_results.py`):

- The header, then **Test Environment**: the first report's machine (CPU, cores, memory, platform, drives; under WSL the Windows host's drives), the .NET version, when the first run started and the last one ended (its start plus its runtime), and the time between them. Every time in the comparison and in a chart's title is UTC, and says so.
- **Six to eight tables**: the runs (sorted by runtime, not ranked: the runtime includes the warmup, which the warmup table already ranks), then the tables ranking the runs: event, API and write API throughput (average, peak, minimum without zeros, standard deviation, CV%, and for the APIs the total requests and the average, p95 and p99 response times k6 measured, which the main report records in `results.phase3_api` and `results.phase4_write_api`, plus the errors for the write API, and each throughput's ramp: how much slower the first 10 % of its samples were than the second half, which shows a service still warming up during the measured phase (`Summaries/Ramp`, not ranked); a report written before the response times were recorded shows N/A, with no medal; the write API table lists only the runs that have a write test, and is left out when none has), the warmup's time to steady state (the total, ranked lowest first, then each part's count and seconds, a count that wasn't steady marked `!`; only runs whose report recorded the warmup, and left out when none has), the service's CPU (average and peak, the average during the event test and the read API test, and the CPU time per event and per API call) and memory. Then the machine's CPU and memory during each run, in run order and not ranked: they measure the whole machine (under WSL2 the memory the VM holds), not the service. Standard deviation and CV% are shown without medals: they tell whether a service runs steadily or in bursts, but a slower service varies less, so ranking them rewards the slowest. Each ranked column awards 🥇🥈🥉 to its three best distinct values (within 0.001), highest or lowest first as the column says; ties share a medal. A CPU or memory value with no process sample in the measured window is unmeasured, not 0: it shows N/A, gets no medal or highlight, and its run is listed last. A run whose read or write API test was aborted (`was_aborted` in its report) has partial numbers: it is marked "(aborted)" in every table, takes no place on any podium, gets no medal or highlight, and is listed last in each ranked table; a warning below the runs table names it and the abort's reason.
- **Performance Highlights**: the best run on four measures (fastest events and API, lowest average CPU and peak memory), and on write API throughput when a run has a write test; a tie goes to the run that comes first. Only runs with a value that weren't aborted compete; when none is left, the line says "not measured".

It is pure apart from the write: `Metrics.Measure` turns each report into a `RunMetrics`; `Tables` holds the eight tables as data (`Table`, `Column`: plain or ranked) and `MarkdownTable.Lines` writes any of them, with `Medals` deciding each podium; `TestEnvironment` and `Highlights` write their sections; `ComparisonMarkdown.Lines` puts them together, given the time and the .NET version the shell reads. It returns `Line`s: a `Line` holds no line break. The text in a report is cleaned where it enters (`ServiceName` when the service is measured, the loader when a file is read back), so a break there is a bug and throws. Numbers and dates are written the same way in every culture. The lines end with the platform's line break.

## The system information

`ISystemInfoDetector` describes the machine a run was measured on (`SystemInfo`: the operating system, `CpuInfo`, `RamInfo`, the `DiskInfo`s); Orchestration puts it in the report. It is the slice's one interface, because there are two implementations, and `AddReporting` picks one, once:

- **`LinuxSystemInfoDetector`** reads `/etc/os-release` (the distribution's name), `/proc/version` and `/run/WSL` (WSL1 or WSL2), `/proc/cpuinfo` and `/proc/meminfo`, and runs `lsblk`. Under WSL2 the RAM and the disks are the Windows host's, asked of PowerShell (`Win32_PhysicalMemory`, `Get-PhysicalDisk`), because WSL only sees its virtual machine; when PowerShell can't tell, they come from `/proc/meminfo` and `lsblk`.
- **`WindowsSystemInfoDetector`** asks WMI for the CPU and RAM (`Win32_Processor`, `Win32_PhysicalMemory`) and PowerShell's `Get-PhysicalDisk` for the disks, or WMI's `Win32_DiskDrive` when PowerShell can't tell. WMI is only compiled in when the project is built on Windows.

The detectors are shells: they read files and run commands (through `CommandRunner`, with a time limit), and pure parsers (`ProcCpuinfo`, `ProcMeminfo`, `OsRelease`, `WslKernel`, `Lsblk`, `PhysicalDisks`, `PhysicalMemory`, `WmiHardware`) decide what the text says. A read or a command that fails is a `Result` failure with the reason (not there, not readable, not installed, timed out, exited with an error): the detector logs it as a warning and falls back, and with nothing left the part is unknown (`Undetected`: "Unknown CPU", 0 GB, no disks). So `GetSystemInfoAsync` always returns a description; it is detected at the first call and shared by every later one. Numbers are read and written in the invariant culture, and the text the machine reports (the CPU's model, the distribution, a disk's name, the manufacturer) is cleaned where it enters with `ControlCharacters.Clean`, so it stays on one line; listed disks are whole disks of at least 500 GiB (not virtual ones on Windows), their size written as "931.5G" or "1.9T".

## Structure

| Path | Role |
|---|---|
| `ReportGenerator.cs`, `TestReportLoader.cs` | Shell: write the files a report gives, and read reports back from a folder. |
| `ChartGenerator.cs` | Shell: writes the chart's PNG. |
| `ComparisonReportGenerator.cs` | Shell: writes the Markdown comparison. |
| `TestReport.cs` and its parts (`PhaseTimestamps`, `MonitoredProcess`, `TestConfiguration`, `TestResults`, `WarmupResults`, `PublishResults`, `ConsumeResults`, `ApiResults`, `ContainerInfo`), the samples (`ThroughputMetricSample`, `ProcessResourceSample`, `SystemResourceSample`, `ContainerResourceSample`) | Public data: the report. |
| `ServiceCollectionExtensions.cs` | `AddReporting()`. |
| `Files/` | `ReportFiles` (pure: the files' names and content, and reading them back), `ReportText` (pure: cleans a report read back), `ReportFileName`, `ReportJson` (the serializer options), `Iso8601DateTimeConverter`, `ReportFile` (a file's name and JSON), and the files' JSON shapes (`*Json`). |
| `Summaries/` | `SampleStatistics` (pure: averages, deviations, the series' summaries), `MeasuredWindow` (the resource samples the summaries cover), and the summaries `ThroughputSummary`, `ResourceSummary`. |
| `Charts/` | `ChartContent`, `PhaseMarks`, `Legends` (pure: what the chart shows); `PanelDrawing`, `ChartImage` (draw it on new plots and encode the PNG); the content's data (`Chart`, `Panel`, `Series`, `AxisLabel`, `PhaseLine`, `PhaseLabel`, `ResourceColors`, `YAxis`) and the configuration (`ChartConfig`, `ChartColors`, …). |
| `Comparisons/` | `ComparisonMarkdown`, `Metrics`, `Tables`, `MarkdownTable`, `Medals`, `TestEnvironment`, `Highlights`, `Formatting` (pure: the comparison's lines and file name); `RunMetrics`, `Table`, `Column` (a union), `Podium` (data). |
| `ISystemInfoDetector.cs`, `SystemInfo.cs`, `CpuInfo.cs`, `RamInfo.cs`, `DiskInfo.cs` | The detector's interface and the machine it describes (public data). |
| `Linux/` | `LinuxSystemInfoDetector` (shell); `ProcCpuinfo`, `ProcMeminfo`, `OsRelease`, `WslKernel`, `Lsblk`, `TextLines` (pure: what the files and `lsblk` say). |
| `Windows/` | `WindowsSystemInfoDetector` (shell); `PhysicalDisks`, `PhysicalMemory`, `PowerShellJson`, `PowerShell`, `WmiHardware` (pure: the PowerShell queries and what their JSON says; what WMI says); `PhysicalDisk`, `MemoryModule`, `WmiProcessor`, `WmiMemoryModule`, `WmiDiskDrive` (data). |
| `Hardware/` | `DiskSize`, `DiskType`, `MemoryType`, `Undetected` (pure: which disks are listed and how, the disk and memory types, an undetected part). |
| `Commands/` | `CommandRunner` (shell): runs a command with a time limit; every way it can fail is a `Result` failure. |
| `ValueObjects/` | `ResultsOutputFolder` (on the base `FolderPath`), `ResultsSourceFolder` (on the base `ExistingFolderPath`: the folder must exist), `ReportsToCompare`, `FilePath` (a file the slice wrote: the chart, the comparison), `Line` (one line, no line break). |

The pure code is unit-tested in `PerformanceTester.Reporting.Tests`. Integration tests (`PerformanceTester.Reporting.IntegrationTests`) write and read real files, check each file whole against checked-in golden files (`GoldenFiles/`, see `docs/testing.md`), read reports back and compare them whole with the ones written, draw charts (also from reports read back), generate comparisons (also from reports read back, and when the file can't be written), detect the machine they run on, and run real commands with `CommandRunner` (output, not installed, failing, timing out).
