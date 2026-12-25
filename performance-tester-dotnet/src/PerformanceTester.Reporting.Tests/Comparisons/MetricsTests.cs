using PerformanceTester.Functional;
using PerformanceTester.Reporting.Comparisons;
using PerformanceTester.Reporting.Tests.Files;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MetricsTests
{
    public sealed class Measure
    {
        [Fact]
        public void ReportWithASummary_RanksTheFiguresItStores()
        {
            var report = Reports.WithSamples();

            var run = Metrics.Measure(report);
            Assert.Equal(50, run.Events.AvgRate);
            Assert.Equal(120, run.Api.AvgRate);
            Assert.Equal(16.17, run.AverageCpu);
            Assert.Equal(20, run.PeakCpu);
            Assert.Equal(41, run.PeakMemory);
            Assert.Equal(35, run.AverageSystemCpu);
            Assert.Equal(40, run.PeakSystemCpu);
            Assert.Equal(8050, run.AverageSystemMemory);
            Assert.Equal(16.18, run.EventsCpu);
            Assert.Equal(7.89, run.CpuMsPerEvent);
        }

        [Fact]
        public void ReportWithASummary_ComputesNothingAgainFromTheSamples()
        {
            // The samples alone would give other numbers: the stored ones are ranked.
            var report = Reports.WithSamples();
            var events = Reports.Summary.Events with { AvgRate = 47.5, PeakRate = 99, Margin = 1.25, RampPercent = 7.5 };
            var cpu = Reports.Summary.Cpu with { MsPerEvent = 0.125, MsPerEventMargin = 0.01 };
            var summary = Reports.Summary with { Events = events, Cpu = cpu };
            var stored = report with { Summary = summary };

            var run = Metrics.Measure(stored);
            Assert.Equal(47.5, run.Events.AvgRate);
            Assert.Equal(99, run.Events.PeakRate);
            Assert.Equal(1.25, run.Margins.EventsRate);
            Assert.Equal(7.5, run.EventsRamp);
            Assert.Equal(0.125, run.CpuMsPerEvent);
            Assert.Equal(0.01, run.Margins.CpuMsPerEvent);
        }

        [Fact]
        public void WithoutASummary_RanksOnlyTheStoredThroughputs()
        {
            // A report written before the summary was stored.
            var report = Reports.WithSamples() with { Summary = null };

            var run = Metrics.Measure(report);
            Assert.Equal(50.0004, run.Events.AvgRate);
            Assert.Equal(119.996, run.Api.AvgRate);
            Assert.Equal(0, run.Events.PeakRate);
            Assert.IsType<Option<double>.None>(run.AverageCpu);
            Assert.IsType<Option<double>.None>(run.PeakCpu);
            Assert.IsType<Option<double>.None>(run.AverageMemory);
            Assert.IsType<Option<double>.None>(run.PeakMemory);
            Assert.IsType<Option<double>.None>(run.PeakSystemCpu);
            Assert.IsType<Option<double>.None>(run.CpuMsPerEvent);
            Assert.IsType<Option<double>.None>(run.EventsRamp);
        }
    }
}
