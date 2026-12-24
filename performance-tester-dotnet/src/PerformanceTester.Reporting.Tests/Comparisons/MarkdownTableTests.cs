using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MarkdownTableTests
{
    private static string ReadLastTwoCells(string row)
    {
        var cells = row.Split(" | ");
        var lastTwo = cells.TakeLast(2);
        return string.Join(" | ", lastTwo);
    }

    // The three response time cells, before the last cell (the ramp).
    private static string ReadResponseTimeCells(string row)
    {
        var cells = row.Split(" | ");
        var beforeRamp = cells.SkipLast(1).TakeLast(3);
        var joined = string.Join(" | ", beforeRamp);
        return $"{joined} |";
    }

    public sealed class Render
    {
        [Fact]
        public void SeveralRuns_SortsThemBestFirstAndAwardsMedals()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var pythonReport = Runs.Of("python", runtime: 40, cpu: 10);
            var bunReport = Runs.Of("bun", runtime: 50, cpu: 10);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(goReport),
                Metrics.Measure(rustReport),
                Metrics.Measure(pythonReport),
                Metrics.Measure(bunReport),
            ];
            string[] expected =
            [
                "### Process Memory Usage (sorted by Avg - lower is better)",
                "",
                "| # | Process | Avg Memory (MiB) | Peak Memory (MiB) |",
                "|---|---------|------------------|-------------------|",
                "| 1 | go | 40.56 ±3.0% 🥇 | 41.00 ±3.0% 🥇 |",
                "| 2 | rust | 40.56 ±3.0% 🥇 | 41.00 ±3.0% 🥇 |",
                "| 3 | python | 40.56 ±3.0% 🥇 | 41.00 ±3.0% 🥇 |",
                "| 4 | bun | 40.56 ±3.0% 🥇 | 41.00 ±3.0% 🥇 |",
                "",
                Tables.Memory.Notes[0],
                "",
            ];

            var lines = MarkdownTable.Render(Tables.Memory, runs);
            Assert.Equal(expected, lines);
        }

        [Fact]
        public void TheEvents_ShowsTheMarginAndSharesAMedalWithinTheNoise()
        {
            // 100 vs 98 events/s, each ±5 or so: within the noise, so both get gold. 60 is far below: silver.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var pythonReport = Runs.Of("python", runtime: 30, cpu: 10);
            var goRates = Runs.WithEventsAverage(goReport, average: 100, margin: 5.25);
            var rustRates = Runs.WithEventsAverage(rustReport, average: 98, margin: 5.25);
            var pythonRates = Runs.WithEventsAverage(pythonReport, average: 60, margin: 5.25);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(goRates),
                Metrics.Measure(rustRates),
                Metrics.Measure(pythonRates),
            ];

            var lines = MarkdownTable.Render(Tables.Events, runs);
            Assert.Matches(@"^\| 1 \| go \| [0-9.]+ ±[0-9.]+% 🥇 \|", lines[4]);
            Assert.Matches(@"^\| 2 \| rust \| [0-9.]+ ±[0-9.]+% 🥇 \|", lines[5]);
            Assert.Matches(@"^\| 3 \| python \| [0-9.]+ ±[0-9.]+% 🥈 \|", lines[6]);
        }

        [Fact]
        public void TheEvents_AMarginIsUnknown_ShowsItAsUnknownAndSharesTheMedal()
        {
            // An event test too short to estimate its noise (a few 500 ms windows): its 100 events/s shows ±?, not as
            // exact, and the 60 events/s run shares its gold instead of losing to it on a gap nobody can size.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var pythonReport = Runs.Of("python", runtime: 30, cpu: 10);
            var goRates = Runs.WithEventsAverage(goReport, average: 100, margin: 5.25);
            var goShort = Runs.WithUnknownMargins(goRates);
            var pythonRates = Runs.WithEventsAverage(pythonReport, average: 60, margin: 5.25);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(goShort),
                Metrics.Measure(pythonRates),
            ];

            var lines = MarkdownTable.Render(Tables.Events, runs);
            Assert.StartsWith("| 1 | go | 100.00 ±? 🥇 |", lines[4]);
            Assert.Matches(@"^\| 2 \| python \| 60\.00 ±[0-9.]+% 🥇 \|", lines[5]);
        }

        [Fact]
        public void TheEvents_DoesNotRankThePeakOrTheMinimum()
        {
            // A peak or a minimum is one 500 ms window: shown, never given a medal.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);

            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goReport)];
            var lines = MarkdownTable.Render(Tables.Events, runs);
            Assert.StartsWith("| 1 | go | 50.00 🥇 | 50.13 | 50.13 | ", lines[4]);
        }

        [Fact]
        public void TheApi_PercentilesAreOneStepApart_SharesTheMedal()
        {
            // 0.12 against 0.13 ms is an 8 % gap, but one step of the 0.01 ms the times are kept to: within their margins.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var goTimed = Runs.WithResponseTimes(goReport, average: 0.10, p95: 0.12, p99: 0.20);
            var rustTimed = Runs.WithResponseTimes(rustReport, average: 0.11, p95: 0.13, p99: 0.30);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goTimed), Metrics.Measure(rustTimed)];

            var lines = MarkdownTable.Render(Tables.Api, runs);
            Assert.Contains("| 0.12 ±0.01 🥇 | 0.20 ±0.01 🥇 |", lines[4]);
            Assert.Contains("| 0.13 ±0.01 🥇 | 0.30 ±0.01 🥈 |", lines[5]);
        }

        [Fact]
        public void TheMemory_SharesTheMedalWithinTheSpreadBetweenRuns()
        {
            // Go at 20.93 MiB and Rust at 21.00 differ by less than two identical runs do; .NET at 44 MiB doesn't.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var dotnetReport = Runs.Of("dotnet", runtime: 30, cpu: 10);
            var go = Runs.WithMemory(goReport, 20.93);
            var rust = Runs.WithMemory(rustReport, 21.00);
            var dotnet = Runs.WithMemory(dotnetReport, 44.00);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust), Metrics.Measure(dotnet)];

            var lines = MarkdownTable.Render(Tables.Memory, runs);
            Assert.Equal("| 1 | go | 20.93 ±3.0% 🥇 | 20.93 ±3.0% 🥇 |", lines[4]);
            Assert.Equal("| 2 | rust | 21.00 ±3.0% 🥇 | 21.00 ±3.0% 🥇 |", lines[5]);
            Assert.Equal("| 3 | dotnet | 44.00 ±3.0% 🥈 | 44.00 ±3.0% 🥈 |", lines[6]);
        }

        [Fact]
        public void TheRuns_SortsByRuntimeWithoutMedals()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var pythonReport = Runs.Of("python", runtime: 40, cpu: 10);
            var bunReport = Runs.Of("bun", runtime: 50, cpu: 10);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(goReport),
                Metrics.Measure(rustReport),
                Metrics.Measure(pythonReport),
                Metrics.Measure(bunReport),
            ];
            string[] expectedRows =
            [
                "| 1 | 2026-12-17 09:05:07 | rust | 20.00 | 100 | 100 | 30s | 1 |",
                "| 2 | 2026-12-17 09:05:07 | go | 30.00 | 100 | 100 | 30s | 1 |",
                "| 3 | 2026-12-17 09:05:07 | python | 40.00 | 100 | 100 | 30s | 1 |",
                "| 4 | 2026-12-17 09:05:07 | bun | 50.00 | 100 | 100 | 30s | 1 |",
            ];

            var lines = MarkdownTable.Render(Tables.Runs, runs);
            Assert.Equal("|---|-----------------|---------|--------------|--------|-----------------|--------------|---------|", lines[3]);
            Assert.Equal(expectedRows, lines.Skip(4).Take(4));
        }

        [Fact]
        public void TableWithNotes_EndsWithEachNoteFollowedByABlankLine()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goReport)];

            var lines = MarkdownTable.Render(Tables.Events, runs);
            Assert.StartsWith("†Ramp %:", lines[^2]);
            Assert.Equal("", lines[^1]);
            Assert.Equal("", lines[^3]);
            Assert.StartsWith("***CV%:", lines[^4]);
        }

        [Fact]
        public void TheApi_ShowsTheMeasuredResponseTimesAndNoMedalWhenMissing()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var oldReport = Runs.Of("old", runtime: 40, cpu: 10);
            var goTimed = Runs.WithResponseTimes(goReport, average: 0.5, p95: 0.9, p99: 1.2);
            var rustTimed = Runs.WithResponseTimes(rustReport, average: 0.6, p95: 1.0, p99: 1.5);
            var oldUntimed = Runs.WithResponseTimes(oldReport, average: null, p95: null, p99: null);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(goTimed),
                Metrics.Measure(rustTimed),
                Metrics.Measure(oldUntimed),
            ];
            string[] expectedTimes =
            [
                "0.50 | 0.90 ±0.01 🥇 | 1.20 ±0.01 🥇 |",
                "0.60 | 1.00 ±0.01 🥈 | 1.50 ±0.01 🥈 |",
                "N/A | N/A | N/A |",
            ];

            var lines = MarkdownTable.Render(Tables.Api, runs);
            Assert.EndsWith("| Avg Response Time (ms)**** | P95 (ms) | P99 (ms) | Ramp %† |", lines[2]);
            var times = lines.Skip(4).Take(3).Select(ReadResponseTimeCells);
            Assert.Equal(expectedTimes, times);
        }

        [Fact]
        public void TheCpu_RanksTheCpuTimePerUnitOfWorkAndShowsTheCpuPercentWithoutMedals()
        {
            // One sample in the event test (5.12 s to 10 s: 100 events) and one in the API test (11 s to 41 s: 2,999
            // successful calls). go: 20 % then 50 %, so 0.2 × 4.87655 s / 100 events = 9.753 ms an event, and
            // 0.5 × 30 s / 2,999 = 5.002 ms a call. rust: half of that.
            var goReport = Runs.Of("go", runtime: 30, cpu: 0);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 0);
            var go = Runs.WithPhaseCpu(goReport, eventsCpu: 20, apiCpu: 50);
            var rust = Runs.WithPhaseCpu(rustReport, eventsCpu: 10, apiCpu: 25);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust)];
            string[] expectedRows =
            [
                "| 1 | rust | 4.877 🥇 | 2.501 🥇 | N/A | 17.50 | 25.00 | 10.00 | 25.00 | N/A |",
                "| 2 | go | 9.753 🥈 | 5.002 🥈 | N/A | 35.00 | 50.00 | 20.00 | 50.00 | N/A |",
            ];

            var lines = MarkdownTable.Render(Tables.Cpu, runs);
            Assert.Equal("| # | Process | CPU ms/event* | CPU ms/call* | CPU ms/write* | Avg CPU %** | Peak CPU %** | Events CPU %*** | API CPU %*** | Write CPU %*** |", lines[2]);
            Assert.Equal(expectedRows, lines.Skip(4).Take(2));
        }

        [Fact]
        public void TheCpu_AFasterServiceUsesMoreCpuPercent_RanksItFirstOnTheCostOfItsWork()
        {
            // dotnet runs at twice python's CPU % or more, but does the events in 1 s instead of 4.88 s and answers four
            // times the calls: 0.4 × 1 s / 100 = 4 ms an event and 0.8 × 30 s / 12,000 = 2 ms a call. The slower python
            // spends less CPU a second and more on each unit of work.
            var pythonReport = Runs.Of("python", runtime: 30, cpu: 0);
            var dotnetReport = Runs.Of("dotnet", runtime: 20, cpu: 0);
            var python = Runs.WithPhaseCpu(pythonReport, eventsCpu: 20, apiCpu: 50);
            var dotnetCpu = Runs.WithPhaseCpu(dotnetReport, eventsCpu: 40, apiCpu: 80);
            var dotnetEvents = Runs.WithEventTestOf(dotnetCpu, seconds: 1);
            var dotnet = Runs.WithReadErrors(dotnetEvents, requests: 12000, failed: 0);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(python), Metrics.Measure(dotnet)];
            string[] expectedRows =
            [
                "| 1 | dotnet | 4.000 🥇 | 2.000 🥇 | N/A | 60.00 | 80.00 | 40.00 | 80.00 | N/A |",
                "| 2 | python | 9.753 🥈 | 5.002 🥈 | N/A | 35.00 | 50.00 | 20.00 | 50.00 | N/A |",
            ];

            var lines = MarkdownTable.Render(Tables.Cpu, runs);
            Assert.Equal(expectedRows, lines.Skip(4).Take(2));
        }

        [Fact]
        public void TheCpu_RanksTheCpuTimePerWriteCallWithItsMargin()
        {
            // go spends 0.5 ms ± 0.02 a write, rust 0.4 ms ± 0.02: apart beyond their noise, so rust takes the gold. java's
            // 0.41 ms ± 0.02 is within rust's noise and shares it. Sorted by CPU ms/event, the same for all three here.
            var goReport = Runs.Of("go", runtime: 30, cpu: 0);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 0);
            var javaReport = Runs.Of("java", runtime: 40, cpu: 0);
            var go = Runs.WithWriteCpu(goReport, msPerWrite: 0.5, margin: 0.02, percent: 15);
            var rust = Runs.WithWriteCpu(rustReport, msPerWrite: 0.4, margin: 0.02, percent: 12);
            var java = Runs.WithWriteCpu(javaReport, msPerWrite: 0.41, margin: 0.02, percent: 12.3);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust), Metrics.Measure(java)];

            string[] expectedRows =
            [
                "| 1 | go | 0.000 🥇 | N/A | 0.500 ±4.0% 🥈 | 0.00 | 0.00 | 0.00 | N/A | 15.00 |",
                "| 2 | rust | 0.000 🥇 | N/A | 0.400 ±5.0% 🥇 | 0.00 | 0.00 | 0.00 | N/A | 12.00 |",
                "| 3 | java | 0.000 🥇 | N/A | 0.410 ±4.9% 🥇 | 0.00 | 0.00 | 0.00 | N/A | 12.30 |",
            ];

            var lines = MarkdownTable.Render(Tables.Cpu, runs);
            Assert.Equal(expectedRows, lines.Skip(4).Take(3));
        }

        [Fact]
        public void TheMachine_ListsTheRunsInTheOrderTheyRanWithoutMedals()
        {
            // The machine's CPU and memory measure the whole machine, not the service: context, not a ranking.
            var goReport = Runs.Of("go", runtime: 30, cpu: 0);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 0);
            var go = goReport with { TestDate = goReport.TestDate.AddHours(1) };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rustReport)];
            string[] expectedRows =
            [
                "| 1 | rust | 35.00 | 40.00 | 8050.00 |",
                "| 2 | go | 35.00 | 40.00 | 8050.00 |",
            ];

            var lines = MarkdownTable.Render(Tables.SystemWide, runs);
            Assert.Equal("### System-Wide Metrics* (in run order - not ranked)", lines[0]);
            Assert.Equal(expectedRows, lines.Skip(4).Take(2));
        }

        [Fact]
        public void TheEvents_ShowsTheVariationWithoutMedals()
        {
            // A slower service varies less, so the standard deviation and CV% are shown, not ranked.
            var goReport = Runs.Of("go", runtime: 30, cpu: 0);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 0);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goReport), Metrics.Measure(rustReport)];

            var lines = MarkdownTable.Render(Tables.Events, runs);
            var rows = lines.Skip(4).Take(2).ToList();
            var variation = rows.Select(ReadLastTwoCells);
            Assert.All(variation, cells => Assert.DoesNotContain("🥇", cells));
        }

        [Fact]
        public void TheWarmup_RanksTheTimeLostWithItsMargin()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var warmedUp = Runs.WithWarmup(goReport);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(warmedUp)];

            var lines = MarkdownTable.Render(Tables.Warmup, runs);
            Assert.Equal("| # | Process | Lost (s)* | Events Lost (s) | Read Lost (s) | Write Lost (s) | Ran (s)** | Events*** | Read Calls*** | Write Calls*** |", lines[2]);
            Assert.Equal("| 1 | go | 2.00 ±0.50 🥇 | 1.25 | 0.50 | 0.25 | 78.75 | 6000 | 60000 | 12000 |", lines[4]);
        }

        [Fact]
        public void TheWarmup_APartWasNotSteady_MarksItAndDoesNotRankItsLowerBound()
        {
            // Rust's read warmup stopped at its limit before it was steady: its 0.85 s lost is a lower bound, so it can't
            // beat Go's 2.00 s, measured to full speed.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, eventsLost: 0.1, apiSteady: false);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rust), Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Warmup, runs);
            Assert.StartsWith("| 1 | rust | 0.85 ±0.50! | 0.10 | 0.50 | 0.25 | 78.75 | 6000 | 60000! | 12000 |", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | go | 2.00 ±0.50 🥇 |", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void TheWarmup_APartLostLessThanZeroBeyondItsMargin_MarksItAndDoesNotRankIt()
        {
            // Rust's events lost -3 s ± 0.3: its last batches were slower than its first, so its full speed isn't one.
            // -2.25 s would win; it is shown, not ranked. -0.2 s ± 0.3 is noise around zero, and still ranked.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport, eventsLost: -0.2);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, eventsLost: -3);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rust), Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Warmup, runs);
            Assert.StartsWith("| 1 | rust | -2.25 ±0.50! |", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | go | 0.55 ±0.50 🥇 |", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void TheWarmup_TheTimeLostIsWithinTheNoise_SharesTheMedal()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport, eventsLost: 0.1);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, eventsLost: 0.4);
            var javaReport = Runs.Of("java", runtime: 30, cpu: 10);
            var java = Runs.WithWarmup(javaReport, eventsLost: 12);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(java), Metrics.Measure(rust), Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Warmup, runs);
            Assert.StartsWith("| 1 | go | 0.85 ±0.50 🥇 |", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | rust | 1.15 ±0.50 🥇 |", lines[5], StringComparison.Ordinal);
            Assert.StartsWith("| 3 | java | 12.75 ±0.50 🥈 |", lines[6], StringComparison.Ordinal);
        }

        [Fact]
        public void TheWarmup_TheTimeLostWasNotRecorded_ShowsNotMeasuredLast()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport);
            var oldReport = Runs.Of("old", runtime: 30, cpu: 10);
            var oldWarmedUp = Runs.WithWarmup(oldReport);
            var oldWarmup = oldWarmedUp.Results.Phase0Warmup! with { EventsLostSeconds = null, EventsLostMarginSeconds = null };
            var oldResults = oldWarmedUp.Results with { Phase0Warmup = oldWarmup };
            var old = oldWarmedUp with { Results = oldResults };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(old), Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Warmup, runs);
            Assert.StartsWith("| 1 | go | 2.00 ±0.50 🥇 |", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | old | N/A | N/A | 0.50 | 0.25 | 78.75 |", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void TheEvents_ShowsTheStoredRamp()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var ramping = Runs.WithEventsRamp(goReport, 25);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(ramping)];

            var lines = MarkdownTable.Render(Tables.Events, runs);
            Assert.EndsWith("| 25.0 |", lines[4]);
        }

        [Fact]
        public void ARunsApiTestWasAborted_MarksItAndListsItLastWithoutAMedal()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var goTimed = Runs.WithResponseTimes(goReport, average: 0.5, p95: 0.9, p99: 1.2);
            var rustTimed = Runs.WithResponseTimes(rustReport, average: 0.1, p95: 0.2, p99: 0.3);
            var rustAborted = Runs.MarkAborted(rustTimed, "Aborting: 5 consecutive failures detected");
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(rustAborted),
                Metrics.Measure(goTimed),
            ];
            string[] expectedTimes =
            [
                "0.50 | 0.90 ±0.01 🥇 | 1.20 ±0.01 🥇 |",
                "0.10 | 0.20 ±0.01 | 0.30 ±0.01 |",
            ];

            var lines = MarkdownTable.Render(Tables.Api, runs);
            Assert.StartsWith("| 1 | go | ", lines[4]);
            Assert.StartsWith("| 2 | rust (aborted) | ", lines[5]);
            Assert.DoesNotContain("🥇", lines[5]);
            var times = lines.Skip(4).Take(2).Select(ReadResponseTimeCells);
            Assert.Equal(expectedTimes, times);
        }

        [Fact]
        public void TheApi_ShowsTheErrorsAndTheirPercentage()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithReadErrors(goReport, requests: 3000, failed: 3);

            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Api, runs);
            Assert.StartsWith("| # | Process | Successful Requests | Errors | Error % | Avg (calls/s) |", lines[2]);
            Assert.StartsWith("| 1 | go | 2997 | 3 | 0.10 🥇 | ", lines[4]);
        }

        [Fact]
        public void ARunFailedTooManyReads_MarksItAndListsItLastWithoutAMedal()
        {
            // 45 % of rust's reads failed, so they were cheap: it is faster on every measure, and must win nothing.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 1);
            var goTimed = Runs.WithResponseTimes(goReport, average: 0.5, p95: 0.9, p99: 1.2);
            var rustTimed = Runs.WithResponseTimes(rustReport, average: 0.1, p95: 0.2, p99: 0.3);
            var rustFailing = Runs.WithReadErrors(rustTimed, requests: 3000, failed: 1350);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(rustFailing),
                Metrics.Measure(goTimed),
            ];

            var api = MarkdownTable.Render(Tables.Api, runs);
            Assert.StartsWith("| 1 | go | 2999 | 1 | 0.03 🥇 | ", api[4]);
            Assert.StartsWith("| 2 | rust (errors) | 1650 | 1350 | 45.00 | ", api[5]);
            Assert.DoesNotContain("🥇", api[5]);
            var cpu = MarkdownTable.Render(Tables.Cpu, runs);
            Assert.StartsWith("| 1 | go | 4.877 🥇 | ", cpu[4]);
            Assert.DoesNotContain("🥇", cpu[5]);
        }

        [Fact]
        public void ARunFailedExactlyTheMostReadsAllowed_StillRanksIt()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithReadErrors(goReport, requests: 1000, failed: 1);

            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go)];

            var lines = MarkdownTable.Render(Tables.Api, runs);
            Assert.StartsWith("| 1 | go | 999 | 1 | 0.10 🥇 | ", lines[4]);
        }

        [Fact]
        public void ARunWasAborted_GivesItNoMedalInTheOtherTablesEither()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 5);
            var rustAborted = Runs.MarkAborted(rustReport, "the service is down");
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(rustAborted),
                Metrics.Measure(goReport),
            ];
            string[] expectedRows =
            [
                "| 1 | go | 4.877 🥇 | N/A |",
                "| 2 | rust (aborted) | 2.438 | N/A |",
            ];

            var lines = MarkdownTable.Render(Tables.Cpu, runs);
            var rows = lines.Skip(4).Take(2).Select(row => string.Join(" | ", row.Split(" | ").Take(4)) + " |");
            Assert.Equal(expectedRows, rows);
        }

        [Fact]
        public void ARunsWriteTestWasAborted_GivesItNoMedal()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var go = Runs.WithWriteTest(goReport, requests: 600, rate: 300);
            var rustWritten = Runs.WithWriteTest(rustReport, requests: 900, rate: 450);
            var rust = Runs.WriteAborted(rustWritten);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(rust),
                Metrics.Measure(go),
            ];

            var lines = MarkdownTable.Render(Tables.WriteApi, runs);
            Assert.StartsWith("| 1 | go | 600 | 0 | 0.00 🥇 | 300.00 🥇 | ", lines[4]);
            Assert.StartsWith("| 2 | rust (aborted) | 900 | ", lines[5]);
        }

        [Fact]
        public void TheMachine_ARunWasAborted_KeepsTheRunOrder()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var first = Runs.MarkAborted(goReport, "the service is down");
            var second = Runs.Of("rust", runtime: 20, cpu: 10) with { TestDate = first.TestDate.AddMinutes(1) };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(second), Metrics.Measure(first)];

            var lines = MarkdownTable.Render(Tables.SystemWide, runs);
            Assert.StartsWith("| 1 | go (aborted) | ", lines[4]);
            Assert.StartsWith("| 2 | rust | ", lines[5]);
        }

        [Fact]
        public void ARunHasNoProcessSamples_ListsItLastWithoutAMedal()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 5);
            var unmeasuredRun = Runs.Of("unmeasured", runtime: 40, cpu: 1);
            var unmeasuredReport = Runs.MarkUnmeasured(unmeasuredRun);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(unmeasuredReport),
                Metrics.Measure(goReport),
                Metrics.Measure(rustReport),
            ];
            string[] expectedRows =
            [
                "| 1 | rust | 2.438 🥇 | N/A |",
                "| 2 | go | 4.877 🥈 | N/A |",
                "| 3 | unmeasured | N/A | N/A |",
            ];

            var lines = MarkdownTable.Render(Tables.Cpu, runs);
            var rows = lines.Skip(4).Take(3).Select(row => string.Join(" | ", row.Split(" | ").Take(4)) + " |");
            Assert.Equal(expectedRows, rows);
        }
    }
}
