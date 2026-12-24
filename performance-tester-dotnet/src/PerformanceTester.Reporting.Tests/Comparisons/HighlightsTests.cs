using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class HighlightsTests
{
    public sealed class Render
    {
        [Fact]
        public void SeveralRuns_NamesTheBestOnEachMeasureAndTheRunsTiedWithIt()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 0);
            var goCpu = Runs.WithPhaseCpu(goReport, eventsCpu: 10, apiCpu: 20);
            var go = Metrics.Measure(goCpu);
            var fasterEvents = go.Events with { AvgRate = 900, CvRate = 150 };
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 0);
            var rustCpu = Runs.WithPhaseCpu(rustReport, eventsCpu: 4.5, apiCpu: 9);
            var rust = Metrics.Measure(rustCpu) with { Events = fasterEvents, PeakMemory = 12.5 };
            IReadOnlyList<RunMetrics> runs = [go, rust];
            string[] expected =
            [
                "## Performance Highlights",
                "",
                "- **Fastest Event Processing:** rust - 900.00 events/s",
                "- **Fastest API Throughput:** go - 120.00 calls/s (tied with rust: within noise)",
                "- **Lowest CPU per Event:** rust - 2.194 ms",
                "- **Lowest CPU per API Call:** rust - 0.900 ms",
                "- **Lowest Peak Memory Usage:** rust - 12.50 MiB",
                "",
            ];

            var lines = Highlights.Render(runs);
            Assert.Equal(expected, lines);
        }

        [Fact]
        public void ARunHasAWriteTest_NamesTheRunWithTheLowestCpuPerWriteCall()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var goWrites = Runs.WithWriteTest(goReport, requests: 600, rate: 300);
            var goCpu = Runs.WithWriteCpu(goWrites, msPerWrite: 0.5, margin: 0.02, percent: 15);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var rustWrites = Runs.WithWriteTest(rustReport, requests: 900, rate: 450);
            var rustCpu = Runs.WithWriteCpu(rustWrites, msPerWrite: 0.3, margin: 0.02, percent: 13.5);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goCpu), Metrics.Measure(rustCpu)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Lowest CPU per Write Call:** rust - 0.300 ms", lines);
        }

        [Fact]
        public void NoRunHasAWriteTest_LeavesTheWriteCpuOut()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goReport)];

            var lines = Highlights.Render(runs);
            Assert.DoesNotContain(lines, line => line.StartsWith("- **Lowest CPU per Write Call:**", StringComparison.Ordinal));
        }

        [Fact]
        public void AFasterServiceUsesMoreCpuPercent_GivesItTheLowestCpuPerUnitOfWork()
        {
            // python spends less CPU a second, but dotnet does the events in 1 s and four times the calls: 4 ms an event
            // and 2 ms a call against python's 9.753 and 5.002.
            var pythonReport = Runs.Of("python", runtime: 30, cpu: 0);
            var dotnetReport = Runs.Of("dotnet", runtime: 20, cpu: 0);
            var python = Runs.WithPhaseCpu(pythonReport, eventsCpu: 20, apiCpu: 50);
            var dotnetCpu = Runs.WithPhaseCpu(dotnetReport, eventsCpu: 40, apiCpu: 80);
            var dotnetEvents = Runs.WithEventTestOf(dotnetCpu, seconds: 1);
            var dotnet = Runs.WithReadErrors(dotnetEvents, requests: 12000, failed: 0);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(python), Metrics.Measure(dotnet)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Lowest CPU per Event:** dotnet - 4.000 ms", lines);
            Assert.Contains("- **Lowest CPU per API Call:** dotnet - 2.000 ms", lines);
        }

        [Fact]
        public void ARunHasNoProcessSamples_DoesNotGiveItTheLowestCpuOrMemory()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var unmeasuredRun = Runs.Of("unmeasured", runtime: 20, cpu: 1);
            var unmeasuredReport = Runs.MarkUnmeasured(unmeasuredRun);
            IReadOnlyList<RunMetrics> runs =
            [
                Metrics.Measure(unmeasuredReport),
                Metrics.Measure(goReport),
            ];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Lowest CPU per Event:** go - 4.877 ms", lines);
            Assert.Contains("- **Lowest Peak Memory Usage:** go - 41.00 MiB", lines);
        }

        [Fact]
        public void ARunWasAborted_GivesItNoHighlight()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 2, cpu: 1);
            var goRun = Metrics.Measure(goReport);
            var fasterApi = goRun.Api with { AvgRate = 5000 };
            var rustAborted = Runs.MarkAborted(rustReport, "Aborting: 5 consecutive failures detected");
            var rust = Metrics.Measure(rustAborted) with { Api = fasterApi };
            IReadOnlyList<RunMetrics> runs = [rust, goRun];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Fastest API Throughput:** go - 120.00 calls/s", lines);
            Assert.Contains("- **Lowest CPU per Event:** go - 4.877 ms", lines);
            Assert.DoesNotContain(lines, line => line.Contains("rust", StringComparison.Ordinal));
        }

        [Fact]
        public void ARunFailedTooManyReads_GivesItNoHighlight()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var rustReport = Runs.Of("rust", runtime: 2, cpu: 1);
            var goRun = Metrics.Measure(goReport);
            var fasterApi = goRun.Api with { AvgRate = 5000 };
            var rustFailing = Runs.WithReadErrors(rustReport, requests: 3000, failed: 1350);
            var rust = Metrics.Measure(rustFailing) with { Api = fasterApi };
            IReadOnlyList<RunMetrics> runs = [rust, goRun];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Fastest API Throughput:** go - 120.00 calls/s", lines);
            Assert.DoesNotContain(lines, line => line.Contains("rust", StringComparison.Ordinal));
        }

        [Fact]
        public void EveryRunWasAborted_SaysNotMeasured()
        {
            var rustReport = Runs.Of("rust", runtime: 2, cpu: 1);
            var rustAborted = Runs.MarkAborted(rustReport, "the service is down");
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rustAborted)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Fastest API Throughput:** not measured", lines);
        }

        [Fact]
        public void NoRunHasProcessSamples_SaysNotMeasured()
        {
            var unmeasuredRun = Runs.Of("unmeasured", runtime: 20, cpu: 1);
            var unmeasuredReport = Runs.MarkUnmeasured(unmeasuredRun);
            var run = Metrics.Measure(unmeasuredReport);
            IReadOnlyList<RunMetrics> runs = [run];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Lowest CPU per Event:** not measured", lines);
            Assert.Contains("- **Lowest CPU per API Call:** not measured", lines);
            Assert.Contains("- **Lowest Peak Memory Usage:** not measured", lines);
        }

        [Fact]
        public void ARunRecordedItsWarmup_NamesTheRunThatLostTheLeastTime()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var goWarmedUp = Runs.WithWarmup(goReport);
            var oldReport = Runs.Of("old", runtime: 20, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goWarmedUp), Metrics.Measure(oldReport)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Least Time Lost to Warmup:** go - 2.00 s", lines);
        }

        [Fact]
        public void ARunsWarmupWasNotSteady_DoesNotGiveItTheWarmupHighlight()
        {
            // Rust lost 0.85 s, but its read part wasn't steady: a lower bound, so Go's 2.00 s takes the highlight.
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, eventsLost: 0.1, apiSteady: false);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rust), Metrics.Measure(go)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Least Time Lost to Warmup:** go - 2.00 s", lines);
        }

        [Fact]
        public void NoRunsWarmupWasSteady_SaysSoInsteadOfNamingOne()
        {
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, apiSteady: false);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rust)];

            var lines = Highlights.Render(runs);
            Assert.Contains("- **Least Time Lost to Warmup:** not ranked (no run's warmup was steady in every part)", lines);
        }

        [Fact]
        public void NoRunRecordedItsWarmup_LeavesTheWarmupOut()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go)];

            var lines = Highlights.Render(runs);
            Assert.DoesNotContain(lines, line => line.Contains("Warmup", StringComparison.Ordinal));
        }
    }
}
