using System.Globalization;
using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class ComparisonMarkdownTests
{
    private static readonly DateTime GeneratedAt = new(2026, 12, 18, 7, 0, 1, DateTimeKind.Utc);

    private static readonly Version Runtime = new(11, 0, 1);

    public sealed class ToFileName
    {
        [Fact]
        public void AnyCulture_CarriesTheLatestRunsDateInTheGregorianCalendar()
        {
            var first = Runs.Of("go", runtime: 30, cpu: 10);
            var later = first.TestDate.AddMinutes(5);
            var second = Runs.Of("rust", runtime: 20, cpu: 10) with { TestDate = later };
            var reports = Runs.ToCompare(second, first);
            var thai = CultureInfo.GetCultureInfo("th-TH");

            var fileName = Cultures.Under(thai, () => ComparisonMarkdown.ToFileName(reports));
            Assert.Equal("test-report-20261217_091007-summary.md", fileName);
        }
    }

    public sealed class Render
    {
        [Fact]
        public void SeveralRuns_HasTheSectionsInOrder()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var reports = Runs.ToCompare(go);
            string[] expected =
            [
                "# Baseline Comparison Report",
                "## What This Compares",
                "## Test Environment",
                "## Test Runs Overview (sorted by Runtime - not ranked)",
                "## At a Glance (sorted by service - each value with its place in its own table)",
                "## Throughput Comparison",
                "### Event Processing Throughput (sorted by Avg - higher is better)",
                "### API Throughput (sorted by Avg - higher is better)",
                "## Resource Usage Comparison",
                "### Process CPU Usage (sorted by CPU ms/event - lower is better)",
                "### Process Memory Usage (sorted by Avg - lower is better)",
                "### System-Wide Metrics* (in run order - not ranked)",
                "## Performance Highlights",
            ];

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var headings = lines.Where(line => line.StartsWith('#'));
            Assert.Equal(expected, headings);
            Assert.Equal("**Generated:** 2026-12-18 07:00:01 UTC", lines[2]);
        }

        [Fact]
        public void ARunHasAWriteTest_RanksOnlyTheRunsThatHaveOne()
        {
            var goRun = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWriteTest(goRun, requests: 600, rate: 300);
            var rustRun = Runs.Of("rust", runtime: 20, cpu: 10);
            var rust = Runs.WithWriteTest(rustRun, requests: 900, rate: 450);
            var old = Runs.Of("python", runtime: 40, cpu: 10);
            var reports = Runs.ToCompare(go, rust, old);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var heading = lines.IndexOf("### Write API Throughput (sorted by Avg - higher is better)");
            Assert.True(heading > lines.IndexOf("### API Throughput (sorted by Avg - higher is better)"));
            var rows = lines.Skip(heading + 4).TakeWhile(line => line.StartsWith('|')).ToList();
            Assert.Equal(2, rows.Count);
            Assert.StartsWith("| 1 | rust | ", rows[0]);
            Assert.StartsWith("| 2 | go | ", rows[1]);
            Assert.Contains("- **Fastest Write API Throughput:** rust - 450.00 calls/s", lines);
        }

        [Fact]
        public void ARunRecordedItsWarmup_ShowsOnlyTheRunsThatDid()
        {
            var goRun = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goRun);
            var old = Runs.Of("python", runtime: 40, cpu: 10);
            var reports = Runs.ToCompare(go, old);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var heading = lines.IndexOf("### Warmup: Time Lost Before Full Speed (sorted by Lost - lower is better)");
            Assert.True(heading > lines.IndexOf("### API Throughput (sorted by Avg - higher is better)"));
            var rows = lines.Skip(heading + 4).TakeWhile(line => line.StartsWith('|')).ToList();
            Assert.Single(rows);
            Assert.StartsWith("| 1 | go | 2.00 ", rows[0]);
        }

        [Fact]
        public void NoRunRecordedItsWarmup_LeavesTheWarmupOut()
        {
            var old = Runs.Of("python", runtime: 40, cpu: 10);
            var reports = Runs.ToCompare(old);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            Assert.DoesNotContain(lines, line => line.StartsWith("### Warmup", StringComparison.Ordinal));
        }

        [Fact]
        public void AnyCulture_IsTheSame()
        {
            var go = Runs.Of("go", runtime: 30.5, cpu: 10.25);
            var rust = Runs.Of("rust", runtime: 20.75, cpu: 4.5);
            var reports = Runs.ToCompare(go, rust);
            var invariant = Cultures.Under(CultureInfo.InvariantCulture, () => ComparisonMarkdown.Render(reports, GeneratedAt, Runtime));

            var german = Cultures.Under(Cultures.German, () => ComparisonMarkdown.Render(reports, GeneratedAt, Runtime));
            Assert.Equal(invariant, german);
            var germanTexts = german.Select(line => line.Value);
            Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust | 20.75 | 100 | 100 | 30s | 1 |", germanTexts);
        }

        [Fact]
        public void ARunWasAborted_NamesItAndWhyBelowTheOverview()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var abortedRun = Runs.Of("rust", runtime: 2, cpu: 1);
            var rust = Runs.MarkAborted(abortedRun, "Aborting: 5 consecutive\nfailures detected");
            var reports = Runs.ToCompare(go, rust);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Aborted runs:**", StringComparison.Ordinal));
            Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
            Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
            Assert.Equal("- rust: read API test aborted (Aborting: 5 consecutive failures detected)", lines[warning + 2]);
            Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust (aborted) | 2.00 | 100 | 100 | 30s | 1 |", lines);
        }

        [Fact]
        public void ARunFailedTooManyReads_NamesItAndHowManyBelowTheOverview()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var failingRun = Runs.Of("rust", runtime: 2, cpu: 1);
            var rust = Runs.WithReadErrors(failingRun, requests: 3000, failed: 1350);
            var reports = Runs.ToCompare(go, rust);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Runs with failed requests:** more than 0.1 %", StringComparison.Ordinal));
            Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
            Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
            Assert.Equal("- rust: 1350 of 3000 (45.00 %) read API requests failed", lines[warning + 2]);
            Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust (errors) | 2.00 | 100 | 100 | 30s | 1 |", lines);
        }

        [Fact]
        public void AServiceDidntStoreEveryEvent_NamesItAndGivesItNoMedal()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var lossyRun = Runs.Of("rust", runtime: 2, cpu: 1);
            var rust = Runs.WithEventsStored(lossyRun, 60);
            var reports = Runs.ToCompare(go, rust);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Runs whose stored rows don't match their work:**", StringComparison.Ordinal));
            Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
            Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
            Assert.Equal("- rust: 60 rows stored for 100 events", lines[warning + 2]);
            Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust (not stored) | 2.00 | 100 | 60 | 30s | 1 |", lines);
            Assert.Contains("| 1 | go | 50.00 🥇 | 50.13 | 50.13 | 35.44 | 141.4 | N/A |", lines);
            Assert.Contains("| 2 | rust (not stored) | 50.00 | 50.13 | 50.13 | 35.44 | 141.4 | N/A |", lines);
        }

        [Fact]
        public void AMonitorStoppedEarly_NamesItAndGivesItNoMedal()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var exitedRun = Runs.Of("rust", runtime: 2, cpu: 1);
            var rust = Runs.WithServiceCoverage(exitedRun, samples: 12, largestGap: 29.5, stopReason: "the process exited");
            var reports = Runs.ToCompare(go, rust);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Runs with incomplete monitoring:** the service's or the machine's monitor stopped early or took no sample for more than 5 s", StringComparison.Ordinal));
            Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
            Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
            Assert.Equal("- rust: service process monitoring stopped early (the process exited), after 12 samples; longest gap 29.5 s", lines[warning + 2]);
            Assert.Contains("| 1 | go | 50.00 🥇 | 50.13 | 50.13 | 35.44 | 141.4 | N/A |", lines);
            Assert.Contains("| 2 | rust (incomplete monitoring) | 50.00 | 50.13 | 50.13 | 35.44 | 141.4 | N/A |", lines);
        }

        [Fact]
        public void ARunHadOtherSettings_NamesWhatDiffersAndDescribesTheOthersMachine()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var rust = Runs.Of("rust", runtime: 20, cpu: 10);
            var strayRun = Runs.Of("python", runtime: 5, cpu: 1);
            var configuration = strayRun.Configuration with { NumEvents = 10, ApiDuration = "5s" };
            var cpu = strayRun.System.Cpu with { Model = "Other CPU" };
            var system = strayRun.System with { Cpu = cpu };
            var stray = strayRun with { Configuration = configuration, System = system, TesterVersion = "1.0.0+abcdef0123456789" };
            var python = Runs.WithEventsStored(stray, 10);
            var reports = Runs.ToCompare(python, go, rust);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Runs with other settings:**", StringComparison.Ordinal));
            Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
            Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
            Assert.Equal(
                "- python: events 10 (the others 100); API duration 5s (the others 30s); tester abcdef0 (the others not recorded); CPU Other CPU (the others Test CPU)",
                lines[warning + 2]);
            Assert.Contains("- **CPU Model:** Test CPU", lines);
            Assert.Contains(lines, line => line.StartsWith("| 1 | 2026-12-17 09:05:07 | python (other settings) |", StringComparison.Ordinal));
            Assert.Contains("| 3 | python (other settings) | 50.00 | 50.13 | 50.13 | 35.44 | 141.4 | N/A |", lines);
        }

        [Fact]
        public void NoRunWasAborted_HasNoAbortWarning()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var reports = Runs.ToCompare(go);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            Assert.DoesNotContain(lines, line => line.Contains("Aborted runs", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, line => line.Contains("Runs with failed requests", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, line => line.Contains("Runs whose stored rows", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, line => line.Contains("Runs with other settings", StringComparison.Ordinal));
        }

        [Fact]
        public void AReportHoldsALineBreak_Throws()
        {
            // Text is cleaned where it enters; a report built in memory with a line break is a bug in its caller.
            var broken = Runs.Of("my\nservice", runtime: 30, cpu: 10);
            var reports = Runs.ToCompare(broken);

            Assert.Throws<InvalidOperationException>(() => ComparisonMarkdown.Render(reports, GeneratedAt, Runtime));
        }

        [Fact]
        public void AnyRuns_SaysWhatTheComparisonIsForBelowTheHeading()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var reports = Runs.ToCompare(go);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            Assert.Equal("## What This Compares", lines[4]);
            Assert.StartsWith("**A baseline, not a race.**", lines[6], StringComparison.Ordinal);
            Assert.DoesNotContain(lines, line => line.StartsWith("**⚠️ Beyond the baseline:**", StringComparison.Ordinal));
        }

        [Fact]
        public void TheRunsUsedSeveralWorkers_SaysTheyGoBeyondTheBaseline()
        {
            var goRun = Runs.Of("go", runtime: 30, cpu: 10);
            var configuration = goRun.Configuration with { ApiConcurrentWorkers = 4 };
            var go = goRun with { Configuration = configuration };
            var reports = Runs.ToCompare(go);

            var lines = ComparisonMarkdown.Render(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
            Assert.Contains(lines, line => line.StartsWith("**⚠️ Beyond the baseline:** these runs used 4 API workers, not 1", StringComparison.Ordinal));
        }
    }
}
