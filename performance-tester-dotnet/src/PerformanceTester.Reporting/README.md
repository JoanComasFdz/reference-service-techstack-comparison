# PerformanceTester.Reporting

Turns a test run into files: the JSON report (the whole run, samples included), the PNG chart, and a Markdown comparison of several runs. It formats what the other slices collected: the machine the test ran on is detected by SystemMonitoring (`IMachineDetector`), and Orchestration copies it into the report's `SystemInfo`.

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="how-it-works-preview-dark.webp">
  <img alt="The big picture of Reporting, from its how-it-works page" src="how-it-works-preview-light.webp">
</picture></a>

[Open the animated walkthrough](https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/) of the report files, the chart and the comparison. Its source is [how-it-works.html](how-it-works.html).

## Usage

```csharp
builder.Services.AddReporting();   // ChartGenerator, the one class (it logs); the others are static

var written = await ReportGenerator.GenerateReportAsync(resultsFolder, testReport, ct);   // Result<Unit, string>
var chart = await chartGenerator.GenerateChartAsync(resultsFolder, testReport, ct);      // Result<FilePath, string>: the PNG's path
var loaded = await TestReportLoader.LoadFromFolderAsync(sourceFolder, ct);                    // Result<IReadOnlyList<TestReport>, string>
var toCompare = ReportsToCompare.Parse(reports);                                          // Result<ReportsToCompare, string>: fails when there is none; reportsToCompare is its success value
var compared = await ComparisonReportGenerator.GenerateComparisonReportAsync(sourceFolder, reportsToCompare, ct); // Result<FilePath, string>: the .md's path
```

Orchestration builds the `TestReport` (`TestReportContent.Build`) from what the run measured.

- Writing (the report, the chart, the comparison) fails, with the reason, when the folder or a file can't be written.
- Loading fails with a `LoadError`: `FolderNotFound` when listing the folder finds none, `Unreadable` when a report (or a legacy report's supplementary file) is missing or invalid, or the folder can't be read. A folder without reports gives an empty list.
- `ReportsToCompare.Parse` fails on an empty list, so the comparison is never given none: the CLI reports "nothing to compare". `ResultsSourceFolder.Parse` checks only the path, never the disk.

## The report file

One file per run, `test-report-{yyyyMMdd_HHmmss}-{service}.json` (`ReportFiles.Write`, pure): the whole `TestReport` as snake_case JSON, in this order.

| Part | What it holds |
|---|---|
| `test_date`, `total_runtime_seconds`, `phase_timestamps` | When the run started (UTC), how long it ran, and where each phase starts and ends. |
| `monitored_process`, `system` | The service's process (with `cpu_time_resolution_ms`) and the machine. |
| `configuration` | The run's settings, with the warmup's limits (`warmup_events`, `warmup_api_calls`). |
| `results` | What each phase measured: the warmup (`phase0_warmup`: batches, steadiness, time lost before full speed and its margin, from Orchestration's `Warmup/WarmupCost`), the events published and consumed (`events_stored`), each API test (k6's counts and response times with `p95_margin_ms`/`p99_margin_ms`, `cpu_seconds`, `was_aborted`, `abort_reason`; the write test's `rows_stored`). |
| `summary` | Every figure the comparison ranks and the chart shows, computed once when the test ended (`ReportSummaries.Complete`, through `Summaries/`) and rounded there: each throughput's average, peak, minimum, deviation, margin and ramp; the CPU per phase and per unit of work; the CPU and memory of the service, the machine and both containers over the measured window. |
| `monitoring` | For each monitor, its samples inside the measured window, its longest gap, and why it stopped on its own (`Summaries/Coverage`). |
| `*_samples`, `*_container_info` | Every series the monitors and the event and API tests sampled. |

- The comparison and the chart read the stored `summary` (`Summaries/StoredSummary`) and compute nothing again from the samples, so the number that wins a medal is the one in the run's file.
- Values are rounded half to even (`Rounding`: seconds to 3 decimals, rates, CPU and memory to 2, request percentages to 1), nulls are left out, and dates are `yyyy-MM-ddTHH:mm:ss.ffffff` in UTC, the same in every culture. A report read back equals the one written.
- A report read back has its text cleaned (`ReportText.Clean`), so an edited file can't put a line break in a name.
- **Legacy reports**, written before Dec 2026 as a main file and seven supplementary files (the runs in `results/`), still load and compare on their stored throughput averages only (`LegacyReportFiles`); their other figures show as not measured. A missing container file means no container samples; a missing write API file means no write test.

## The chart

`ChartGenerator` draws the report's samples and summary, in memory, as `{report base name}.chart.png`, 2400 px wide: a title and five stacked panels, throughput (events, read and write calls per second), then CPU and RAM for the service, RabbitMQ, PostgreSQL and the machine. Each series has a legend from the summary and a dashed average line; dotted lines mark where each test starts and ends. Averages cover only the measured window (`Summaries/MeasuredWindow`), though the monitors' samples just before and after it are drawn. A report read back draws the same chart. `ChartContent.Build` (pure) decides the content; `PanelDrawing` and `ChartImage` draw it with ScottPlot.

## The comparison

`ComparisonReportGenerator` writes `test-report-{latest run's yyyyMMdd_HHmmss}-summary.md` into the reports' folder. It has: **What This Compares** (the baseline goal, with a warning when the runs used more than one API worker), **Test Environment** (the reference group's machine, .NET version, tester commit, first start and last end, in UTC), the runs table (sorted by runtime) and its warnings, **At a Glance** (each run's figures side by side, each with the place it took in its own table), the ranked tables below, the machine's CPU and memory (not ranked: they measure the whole machine), and **Performance Highlights** (the gold of each main measure, ties named).

| Table | Ranked (best first) | Margin of a run's value | Shown, not ranked |
|---|---|---|---|
| Event throughput | Average events/s, highest | ±% from the run's samples (`MeanMargin`: Student's t, lag-1 autocorrelation) | Peak and minimum (one 500 ms window each), deviation, CV%, ramp |
| API and write API throughput | Average calls/s, highest; P95 and P99, lowest | ±% for calls/s; P95/P99 in ms, from the order statistics of the successful requests (`LoadTestSummary`) | Average response time and successful requests (with one worker, one result with calls/s), errors and error %, peak and minimum, deviation, CV%, ramp. The write table lists only runs with a write test. |
| Warmup | Time lost before full speed (events, read and write parts together), lowest | ±s, the parts' margins combined | Each part's time lost, duration and count. Ranked only when every part was steady and none is below zero beyond its margin (`RunMetrics.IsWarmupLostRanked`); otherwise shown with `!`. |
| CPU | CPU time per event, per read call and per write call, lowest | The phase's CPU samples' relative margin, plus two steps of the CPU clock over the work | Average and peak CPU %, and per phase: ranking CPU % would reward the slowest service. |
| Memory | Average and peak RSS, lowest | ±3 % (`RunMetrics.MemoryMarginShare`: five identical runs spread by 3.7 %) | |

- **Medals** 🥇🥈🥉 go to the first three places. A run shares a place when its gap to that place's first run is within √(m₁² + m₂²) of their margins. A margin that can't be estimated is stored as null and shown `±?`, and shares the place. Error % is exact: equal within 0.1 %. A margin covers the noise inside one run, not between runs; the report says so.
- **Not ranked, flagged and listed last:** a run whose API test was aborted ("(aborted)"), that failed more than 0.1 % of its requests (`RunMetrics.MaxErrorPercent`, "(errors)"), whose service didn't store the work it answered for (`Comparisons/StoredWork`, "(not stored)"), whose service or system monitor stopped or left a gap over 5 s (`Comparisons/MonitorGaps`, "(incomplete monitoring)"), or that isn't comparable ("(other settings)"). A warning names each.
- **Comparable runs** (`Comparisons/Comparability`) share the events, API duration and workers, warmup mode and limits, tester commit, CPU, cores, memory and platform. The largest such group is the reference (the one with the latest run on a tie).
- A value the summary doesn't have is N/A, with no medal or highlight, and its run is listed last.

The comparison is pure apart from the write (`ComparisonMarkdown.Render`, given the time and the .NET version), returns `Line`s that hold no line break, and writes numbers and dates the same in every culture.

## Structure

| Folder | Role |
|---|---|
| (root) | The public API: `ReportGenerator`, `TestReportLoader`, `ComparisonReportGenerator` (static shells), `ChartGenerator` (registered by `AddReporting()`), `ReportSummaries` (pure), and the report's data (`TestReport` and its parts). |
| `Files/` | Pure: the report file's name, JSON and rounding, reading it back, legacy reports. |
| `Summaries/` | Pure, internal: the `summary` and `monitoring` computed when the test ends. |
| `Charts/` | The chart's content (pure), its drawing and its style. |
| `Comparisons/` | Pure: the comparison's tables, medals, sections and which runs can be ranked. |
| `ValueObjects/` | The folders, the reports to compare, a written file's path, a `Line`. |

The pure code is unit-tested in `PerformanceTester.Reporting.Tests`; the integration tests write, read and compare real files, against the golden files (see [the testing rules](../../docs/coding-guidelines/testing-rules.md)).
