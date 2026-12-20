# PerformanceTester.Reporting

Turns a test run into files: the JSON report (the whole run, samples included), the PNG chart, and a Markdown comparison of several runs. It formats what the other slices collected: the machine the test ran on is detected by SystemMonitoring (`IMachineDetector`), and Orchestration copies it into the report's `SystemInfo`.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Reporting, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/) of the report files, the chart and the comparison. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddReporting();   // ReportGenerator, TestReportLoader, ChartGenerator, ComparisonReportGenerator

var written = await reportGenerator.GenerateReportAsync(resultsFolder, testReport, ct);   // Result<Unit, string>
var chart = await chartGenerator.GenerateChartAsync(resultsFolder, testReport, ct);      // Result<FilePath, string>: the PNG's path
var loaded = await reportLoader.LoadFromFolderAsync(sourceFolder, ct);                    // Result<IReadOnlyList<TestReport>, string>
var toCompare = ReportsToCompare.Parse(reports);                                          // Result<ReportsToCompare, string>: fails when there is none; reportsToCompare is its success value
var compared = await comparisonGenerator.GenerateComparisonReportAsync(sourceFolder, reportsToCompare, ct); // Result<FilePath, string>: the .md's path
```

Orchestration builds the `TestReport` (`TestReportContent.Build`) from what the run measured. Writing fails, with the reason, when the folder or a file can't be written. Loading fails when a report's file (or a legacy report's supplementary file) is missing or isn't valid, or the folder can't be read; a folder without reports gives an empty list. `ReportsToCompare.Parse` fails on an empty list, so the comparison is never given none: the CLI reports "nothing to compare" where it reads the reports. Comparing fails when the file can't be written. `ResultsSourceFolder.Parse` checks that the folder exists.

## The report file

`ReportFiles.Write` (pure) turns a `TestReport` into one file, `test-report-{yyyyMMdd_HHmmss}-{service}.json`: the whole record as snake_case JSON. That is the date, runtime, phase timestamps, service, machine, configuration and results (with `phase0_warmup`: the events and API calls the warmup made, how long each part took and whether it was steady; null in older reports; and, for each API test, `was_aborted` and `abort_reason`), then every series of samples: `events_throughput_samples`, `api_throughput_samples`, `write_api_throughput_samples` (`rate` and `cumulative_count`), `process_resource_samples` (CPU, RSS memory, threads), `system_resource_samples` (the machine's CPU and memory), `rabbit_mq_resource_samples` and `postgres_resource_samples` with their `*_container_info` (name and short ID). Nothing in it is computed: averages, peaks and deviations come from the samples, in the comparison (`Metrics.Measure`) and the chart (`ChartContent`), so the file can't disagree with them, and the samples' times show how often each series was sampled. Everything is written and read back as measured, only rounded (`Rounding`), so a report read back equals the one written.

The values are rounded half to even as the original Python tester rounded them (seconds to 3 decimals, rates, CPU and memory to 2, request percentages to 1), indentation is two spaces, nulls are left out, and dates (the test date and the samples' times) are `yyyy-MM-ddTHH:mm:ss.ffffff` in UTC without a time zone, the same in every culture. The service's name is made safe for a file name (`ReportFileName`). `ReportFiles.Read` reads a report back; `TestReportLoader` gives it the file's text. A report read back has its text cleaned (`ReportText.Clean`: each run of control characters becomes a space), so a file someone edited can't put a line break in a name.

**Legacy reports.** Until Dec 2026 a report was eight files: a main file without samples (`test_date` as `yyyy-MM-dd HH:mm:ss`) and seven supplementary files next to it (`….events-throughput.json`, `….api-throughput.json`, `….write-api-throughput.json`, `….resource-metrics.json`, `….system-metrics.json`, `….rabbitmq-metrics.json`, `….postgres-metrics.json`), each with its samples and a summary. The runs in `results/` are in that format, and still compare. A main file without `events_throughput_samples` is legacy: `LegacyReportFiles` reads the samples and container names from the files next to it and ignores their summaries. The events and API throughput, process and system files are required; a missing container file means no container samples, and a missing write API file, as in reports from before the write test, means no write test (`Phase4WriteApi` and the phase 4 timestamps are null). The loader lists only reports, never a legacy supplementary file.

## The chart

`ChartGenerator` draws the chart from the `TestReport`'s samples, in memory; it doesn't read the report's files. A report read back with `TestReportLoader` draws the same chart, so there is one path whether the report was just measured or comes from old results.

- **`ChartContent.Build`** (pure) decides what the chart shows. That's the title, and five stacked panels: throughput (events, API calls and write API calls per second), then CPU (left axis) and RAM (right axis) for the service, RabbitMQ, PostgreSQL and the machine. Each series has its legend (`Legends`: average, minimum, maximum, mode, and for throughput the standard deviation and coefficient of variation) and a dashed average line. Resource summaries, in the charts and the comparison, cover only the measured window (`MeasuredWindow`: from the start of the event test to the end of the last API test, the write API test when there is one). The monitors also sample a few idle seconds before and after it, which are drawn but not averaged. There are also dotted lines where consuming, the API test and the write API test start and end, with a label for each. A series without a sample is left out; a resource panel keeps its two axes.
- **`PanelDrawing.Draw`** draws that content on new ScottPlot plots, and **`ChartImage.Encode`** stacks them into one PNG, 2400 px wide, in memory.
- **`ChartGenerator`** writes the PNG as `{report base name}.chart.png` and returns its path, or a failure when it can't be written.

## The comparison

`ComparisonReportGenerator` writes the Markdown comparison of several reports to their folder, as `test-report-{latest run's yyyyMMdd_HHmmss}-summary.md`. The CLI's `compare` command reads the reports with `TestReportLoader` first. The format is the original Python tester's (`compare_test_results.py`):

- The header, then **Test Environment**: the first report's machine (CPU, cores, memory, platform, drives; under WSL the Windows host's drives), the .NET version, when the first run started and the last one ended (its start plus its runtime), and the time between them. Every time in the comparison and in a chart's title is UTC, and says so.
- **Six to eight tables**: the runs (sorted by runtime, not ranked: the runtime includes the warmup, which the warmup table already ranks), then the tables ranking the runs: event, API and write API throughput (average, peak, minimum without zeros, standard deviation, CV%, and for the APIs the total requests and the average, p95 and p99 response times k6 measured, which the main report records in `results.phase3_api` and `results.phase4_write_api`, plus the errors for the write API, and each throughput's ramp: how much slower the first 10 % of its samples were than the second half, which shows a service still warming up during the measured phase (`Summaries/Ramp`, not ranked); a report written before the response times were recorded shows N/A, with no medal; the write API table lists only the runs that have a write test, and is left out when none has), the warmup's time to steady state (the total, ranked lowest first, then each part's count and seconds, a count that wasn't steady marked `!`; only runs whose report recorded the warmup, and left out when none has), the service's CPU (average and peak, the average during the event test and the read API test, and the CPU time per event and per API call) and memory. Then the machine's CPU and memory during each run, in run order and not ranked: they measure the whole machine (under WSL2 the memory the VM holds), not the service. Standard deviation and CV% are shown without medals: they tell whether a service runs steadily or in bursts, but a slower service varies less, so ranking them rewards the slowest. Each ranked column awards 🥇🥈🥉 to its three best distinct values (within 0.001), highest or lowest first as the column says; ties share a medal. A CPU or memory value with no process sample in the measured window is unmeasured, not 0: it shows N/A, gets no medal or highlight, and its run is listed last. A run whose read or write API test was aborted (`was_aborted` in its report) has partial numbers: it is marked "(aborted)" in every table, takes no place on any podium, gets no medal or highlight, and is listed last in each ranked table; a warning below the runs table names it and the abort's reason.
- **Performance Highlights**: the best run on four measures (fastest events and API, lowest average CPU and peak memory), and on write API throughput when a run has a write test; a tie goes to the run that comes first. Only runs with a value that weren't aborted compete; when none is left, the line says "not measured".

It is pure apart from the write: `Metrics.Measure` turns each report into a `RunMetrics`; `Tables` holds the eight tables as data (`Table`, `Column`: plain or ranked) and `MarkdownTable.Lines` writes any of them, with `Medals` deciding each podium; `TestEnvironment` and `Highlights` write their sections; `ComparisonMarkdown.Lines` puts them together, given the time and the .NET version the shell reads. It returns `Line`s: a `Line` holds no line break. The text in a report is cleaned where it enters (`ServiceName` when the service is measured, the loader when a file is read back), so a break there is a bug and throws. Numbers and dates are written the same way in every culture. The lines end with the platform's line break.

## Structure

| Path | Role |
|---|---|
| `ReportGenerator.cs`, `TestReportLoader.cs` | Shell: write a report's file, and read reports back from a folder. |
| `ChartGenerator.cs` | Shell: writes the chart's PNG. |
| `ComparisonReportGenerator.cs` | Shell: writes the Markdown comparison. |
| `TestReport.cs` and its parts (`PhaseTimestamps`, `MonitoredProcess`, `SystemInfo`, `CpuInfo`, `RamInfo`, `DiskInfo`, `ReportConfiguration`, `TestResults`, `WarmupResults`, `PublishResults`, `ConsumeResults`, `ApiResults`, `ContainerInfo`), the samples (`ThroughputMetricSample`, `ProcessResourceSample`, `SystemResourceSample`, `ContainerResourceSample`) | Public data: the report. |
| `ServiceCollectionExtensions.cs` | `AddReporting()`. |
| `Files/` | `ReportFiles` (pure: the file's name and content, and reading it back), `Rounding` (pure: the report rounded as the file keeps it), `LegacyReportFiles` (pure: reads the samples of a report written as eight files), `ReportText` (pure: cleans a report read back), `ReportFileName`, `ReportJson` (the serializer options), `Iso8601DateTimeConverter`, `ReportFile` (a file's name and JSON). |
| `Summaries/` | `SampleStatistics` (pure: averages, deviations, the series' summaries), `MeasuredWindow` (the resource samples the summaries cover), and the summaries `ThroughputSummary`, `ResourceSummary`. |
| `Charts/` | `ChartContent`, `PhaseMarks`, `Legends` (pure: what the chart shows); `PanelDrawing`, `ChartImage` (draw it on new plots and encode the PNG); the content's data (`Chart`, `Panel`, `Series`, `AxisLabel`, `PhaseLine`, `PhaseLabel`, `ResourceColors`, `YAxis`) and the look (`ChartStyle`: fonts, lines, sizes and colours). |
| `Comparisons/` | `ComparisonMarkdown`, `Metrics`, `Tables`, `MarkdownTable`, `Medals`, `TestEnvironment`, `Highlights`, `Formatting` (pure: the comparison's lines and file name); `RunMetrics`, `Table`, `Column` (a union), `Podium` (data). |
| `ValueObjects/` | `ResultsOutputFolder` (on the base `FolderPath`), `ResultsSourceFolder` (on the base `ExistingFolderPath`: the folder must exist), `ReportsToCompare`, `FilePath` (a file the slice wrote: the chart, the comparison), `Line` (one line, no line break). |

The pure code is unit-tested in `PerformanceTester.Reporting.Tests`. Integration tests (`PerformanceTester.Reporting.IntegrationTests`) write and read real files, check the file whole against checked-in golden files (`GoldenFiles/`, see `docs/testing.md`), read reports back and compare them whole with the ones written, read a checked-in legacy report (`LegacyReports/`) whole, draw charts (also from reports read back), and generate comparisons (also from reports read back, and when the file can't be written).
