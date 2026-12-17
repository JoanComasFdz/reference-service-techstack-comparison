# PerformanceTester.Reporting

Turns a test run into files: the JSON report (a main file and six series of samples), the PNG chart, and a Markdown comparison of several runs. It also detects the machine the test ran on.

For an animated walkthrough of the report files, open [how-it-works.html](how-it-works.html) in a browser. The slice is migrated part by part ([the plan](../../docs/plans/2026-12-16-functional-architecture-plan.md), step 7): the report files are done; the charts, the comparison and the system information follow.

## Usage

```csharp
builder.Services.AddReporting();   // the system info detector for this platform, ReportGenerator, TestReportLoader, ComparisonReportGenerator

var written = await reportGenerator.GenerateReportAsync(resultsFolder, testReport, ct);   // Result<Unit, string>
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

## Structure

The root holds what consumers use; the rest is grouped by concept.

| Path | Role |
|---|---|
| `ReportGenerator.cs`, `TestReportLoader.cs` | Shell: write the files a report gives, and read reports back from a folder. |
| `TestReport.cs` and its parts (`PhaseTimestamps`, `MonitoredProcess`, `TestConfiguration`, `TestResults`, `PublishResults`, `ConsumeResults`, `ApiResults`, `ContainerInfo`), the samples (`ThroughputMetricSample`, `ProcessResourceSample`, `SystemResourceSample`, `ContainerResourceSample`) | Public data: the report. |
| `ServiceCollectionExtensions.cs` | `AddReporting()`. |
| `Files/` | `ReportFiles` (pure: the files' names and content, and reading them back), `ReportFileName`, `ReportJson` (the serializer options), `Iso8601DateTimeConverter`, and the files' JSON shapes. |
| `Summaries/` | `SampleStatistics` (pure: averages, deviations, the series' summaries). |
| `ChartGeneration/`, `ComparisonGeneration/`, `SystemInfoDetection/` | Not migrated yet (steps 7b, 7c, 7d). |
| `ValueObjects/` | `ResultsOutputFolder`, `ResultsSourceFolder`. |

The pure code is unit-tested in `PerformanceTester.Reporting.Tests`, whose folders mirror these. Integration tests (`PerformanceTester.Reporting.IntegrationTests`) write and read real files, check each file's format against the Python tester's (the contract tests), and generate charts and comparisons.
