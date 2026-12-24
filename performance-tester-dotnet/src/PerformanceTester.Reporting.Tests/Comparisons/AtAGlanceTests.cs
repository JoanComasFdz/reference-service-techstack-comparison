using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class AtAGlanceTests
{
    public sealed class Render
    {
        [Fact]
        public void RankedRuns_ListsEachByNameWithItsPlaceOnEachMeasure()
        {
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var rustEvents = Runs.WithEventsAverage(rustReport, average: 400, margin: 0);
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var goEvents = Runs.WithEventsAverage(goReport, average: 500, margin: 0);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(rustEvents), Metrics.Measure(goEvents)];

            var lines = AtAGlance.Render(runs);
            Assert.Equal("## At a Glance (sorted by service - each value with its place in its own table)", lines[0]);
            Assert.Equal("| # | Process | Events/s | Read calls/s | Write calls/s | CPU ms/event | CPU ms/call | CPU ms/write | Peak Memory (MiB) | Warmup lost (s) |", lines[2]);
            Assert.StartsWith("| 1 | go | 500.00 #1 | ", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | rust | 400.00 #2 | ", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void ARunIsNotRanked_ShowsItsValueWithoutAPlace()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var goEvents = Runs.WithEventsAverage(goReport, average: 500, margin: 0);
            var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
            var rustEvents = Runs.WithEventsAverage(rustReport, average: 900, margin: 0);
            var rustAborted = Runs.MarkAborted(rustEvents, "Aborting: 5 consecutive failures detected");
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goEvents), Metrics.Measure(rustAborted)];

            var lines = AtAGlance.Render(runs);
            Assert.StartsWith("| 1 | go | 500.00 #1 | ", lines[4], StringComparison.Ordinal);
            Assert.StartsWith("| 2 | rust (aborted) | 900.00 | ", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void ARunsWarmupWasNotSteady_MarksItsTimeLostAndGivesItNoPlace()
        {
            var goReport = Runs.Of("go", runtime: 30, cpu: 10);
            var go = Runs.WithWarmup(goReport);
            var rustReport = Runs.Of("rust", runtime: 30, cpu: 10);
            var rust = Runs.WithWarmup(rustReport, eventsLost: 0.1, apiSteady: false);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust)];

            var lines = AtAGlance.Render(runs);
            Assert.EndsWith(" | 2.00 #1 |", lines[4], StringComparison.Ordinal);
            Assert.EndsWith(" | 0.85! |", lines[5], StringComparison.Ordinal);
        }

        [Fact]
        public void ARunHasNoWarmupOrWriteTest_ShowsNotMeasured()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go)];

            var lines = AtAGlance.Render(runs);
            Assert.EndsWith(" | N/A |", lines[4], StringComparison.Ordinal);
        }
    }
}
