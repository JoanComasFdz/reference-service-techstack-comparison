# PerformanceTester.Reporting

Turns a test run into files: the JSON report (a main file and six series of samples), the PNG chart, and a Markdown comparison of several runs. It also detects the machine the test ran on.

For an animated walkthrough of the report files and the chart, open [how-it-works.html](how-it-works.html) in a browser. The slice is migrated part by part ([the plan](../../docs/plans/2026-12-16-functional-architecture-plan.md), step 7): the report files and the chart are done; the comparison and the system information follow.

## Usage

```csharp
builder.Services.AddReporting();   // the system info detector for this platform, ReportGenerator, TestReportLoader, ChartGenerator, ComparisonReportGenerator

var written = await reportGenerator.GenerateReportAsync(resultsFolder, testReport, ct);   // Result<Unit, string>
var chart = await chartGenerator.GenerateChartAsync(resultsFolder, testReport, ct);      // Result<string, string>: the PNG's path
var loaded = await reportLoader.LoadFromFolderAsync(sourceFolder, ct);                    // Result<IReadOnlyList<TestReport>, string>
```

`TestReport` is built by Orchestration (`TestReportContent.Build`) from what the run measured. Writing fails, with the reason, when the folder or a file can't be written; loading fails when a report's file is missing or isn't valid, or the folder can't be read. No report in the folder is an empty list.

## The report files

`ReportFiles.Write` (pure) turns a `TestReport` into seven files named `test-report-{yyyyMMdd_HHmmss}-{service}`:

| File | Holds |
|---|---|
| `….json` | The run: date, runtime, machine, phase timestamps, service, configuration, results. |
| `….events-throughput.json`, `….api-throughput.json` | Throughput samples, with average, peak, minimum (zeros left out), standard deviation, coefficient of variation and average response time. |
| `….resource-metrics.json` | The service's CPU, memory and threads. |
| `….system-metrics.json` | The machine's CPU and memory, its processor count, and whether it is WSL2. |
| `….rabbitmq-metrics.json`, `….postgres-metrics.json` | The containers' CPU and memory, with their name and short ID. |

The format matches the original Python tester's: snake_case names, two-space indentation, values rounded half to even (2 or 3 decimals), the main date as `yyyy-MM-dd HH:mm:ss`, and sample times as `yyyy-MM-ddTHH:mm:ss.ffffff` without a time zone. Dates are written the same way in every culture. The service's name is made safe for a file name (`ReportFileName`). `ReportFiles.Read` reads a report back from its main file and the four supplementary files the comparison uses; `TestReportLoader` gives it the files' text.

## The chart

`ChartGenerator` draws the chart from the `TestReport`'s samples, in memory; it doesn't read the report's files. A report read back with `TestReportLoader` draws the same chart, so there is one path whether the report was just measured or comes from old results.

- **`ChartContent.Build`** (pure) decides what the chart shows. That's the title, and five stacked panels: throughput (events and API calls per second), then CPU (left axis) and RAM (right axis) for the service, RabbitMQ, PostgreSQL and the machine. Each series has its legend (`Legends`: average, minimum, maximum, mode, and for throughput the standard deviation and coefficient of variation) and a dashed average line. There are also dotted lines where consuming and the API test start and end, with a label for each. A series without a sample is left out; a resource panel keeps its two axes.
- **`PanelDrawing.Draw`** draws that content on new ScottPlot plots, and **`ChartImage.Encode`** stacks them into one PNG, 2400 px wide, in memory.
- **`ChartGenerator`** writes the PNG as `{report base name}.chart.png` and returns its path, or a failure when it can't be written.

## Structure

The root holds what consumers use; the rest is grouped by concept.

| Path | Role |
|---|---|
| `ReportGenerator.cs`, `TestReportLoader.cs` | Shell: write the files a report gives, and read reports back from a folder. |
| `ChartGenerator.cs` | Shell: writes the chart's PNG. |
| `TestReport.cs` and its parts (`PhaseTimestamps`, `MonitoredProcess`, `TestConfiguration`, `TestResults`, `PublishResults`, `ConsumeResults`, `ApiResults`, `ContainerInfo`), the samples (`ThroughputMetricSample`, `ProcessResourceSample`, `SystemResourceSample`, `ContainerResourceSample`) | Public data: the report. |
| `ServiceCollectionExtensions.cs` | `AddReporting()`. |
| `Files/` | `ReportFiles` (pure: the files' names and content, and reading them back), `ReportFileName`, `ReportJson` (the serializer options), `Iso8601DateTimeConverter`, and the files' JSON shapes. |
| `Summaries/` | `SampleStatistics` (pure: averages, deviations, the series' summaries), and the summaries `ThroughputSummary`, `ResourceSummary`. |
| `Charts/` | `ChartContent`, `PhaseMarks`, `Legends` (pure: what the chart shows); `PanelDrawing`, `ChartImage` (draw it on new plots and encode the PNG); the content's data (`Chart`, `Panel`, `Series`, `AxisLabel`, `PhaseLine`, `PhaseLabel`, `ResourceColors`, `YAxis`) and the configuration (`ChartConfig`, `ChartColors`, …). |
| `ComparisonGeneration/`, `SystemInfoDetection/` | Not migrated yet (steps 7c, 7d). |
| `ValueObjects/` | `ResultsOutputFolder`, `ResultsSourceFolder`. |

The pure code is unit-tested in `PerformanceTester.Reporting.Tests`, whose folders mirror these. Integration tests (`PerformanceTester.Reporting.IntegrationTests`) write and read real files, check each file's format against the Python tester's (the contract tests), draw charts (also from reports read back) and generate comparisons.
