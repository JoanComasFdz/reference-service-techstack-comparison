using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Warnings;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Tests.Warnings;

public sealed class RunWarningsTests
{
    private static readonly TimeSpan TenMs = TimeSpan.FromMilliseconds(10);

    public sealed class FindCoarseCpuTime
    {
        [Fact]
        public void TheCpuTimeSpansFewSteps_WarnsWithTheTestAndTheError()
        {
            // 0.5 s of CPU at a 10 ms clock is 50 steps; two steps off is 4 % of it.
            var cpuTime = TimeSpan.FromSeconds(0.5);
            var coarse = new RunWarning.CpuTimeCoarse("API test", 50, 10, 4);
            var expected = new Option<RunWarning>.Some(coarse);

            var found = RunWarnings.FindCoarseCpuTime("API test", cpuTime, TenMs);
            Assert.Equal(expected, found);
        }

        [Fact]
        public void TheCpuTimeSpansEnoughSteps_DoesNotWarn()
        {
            var cpuTime = TimeSpan.FromSeconds(1);
            var expected = new Option<RunWarning>.None();

            var found = RunWarnings.FindCoarseCpuTime("API test", cpuTime, TenMs);
            Assert.Equal(expected, found);
        }
    }

    public sealed class FindEventsNotStored
    {
        [Fact]
        public void FewerRowsThanEvents_WarnsWithBothCounts()
        {
            var rows = RowCount.Parse(98).OrThrow();
            var events = EventCount.Parse(100).OrThrow();
            var notStored = new RunWarning.EventsNotAllStored(98, 100);
            var expected = new Option<RunWarning>.Some(notStored);

            var found = RunWarnings.FindEventsNotStored(rows, events);
            Assert.Equal(expected, found);
        }

        [Fact]
        public void OneRowPerEvent_DoesNotWarn()
        {
            var rows = RowCount.Parse(100).OrThrow();
            var events = EventCount.Parse(100).OrThrow();
            var expected = new Option<RunWarning>.None();

            var found = RunWarnings.FindEventsNotStored(rows, events);
            Assert.Equal(expected, found);
        }
    }

    public sealed class FindUnreadableLines
    {
        [Fact]
        public void SomeLinesUnreadable_WarnsWithTheTestAndTheCount()
        {
            var lines = LineCount.Parse(3).OrThrow();
            var unreadable = new RunWarning.K6LinesUnreadable("Write API test", 3);
            var expected = new Option<RunWarning>.Some(unreadable);

            var found = RunWarnings.FindUnreadableLines("Write API test", lines);
            Assert.Equal(expected, found);
        }

        [Fact]
        public void EveryLineRead_DoesNotWarn()
        {
            var expected = new Option<RunWarning>.None();

            var found = RunWarnings.FindUnreadableLines("Write API test", LineCount.Zero);
            Assert.Equal(expected, found);
        }
    }

    public sealed class FindMonitoringIncomplete
    {
        [Fact]
        public void AMonitorStoppedOnItsOwn_WarnsWithTheMonitorAndWhy()
        {
            var reason = new Option<string>.Some("the system couldn't be read: Couldn't read /proc/stat");
            var incomplete = new RunWarning.MonitoringIncomplete("system", "the system couldn't be read: Couldn't read /proc/stat");
            var expected = new Option<RunWarning>.Some(incomplete);

            var found = RunWarnings.FindMonitoringIncomplete("system", reason);
            Assert.Equal(expected, found);
        }

        [Fact]
        public void AMonitorRanToTheEnd_DoesNotWarn()
        {
            var noReason = new Option<string>.None();
            var expected = new Option<RunWarning>.None();

            var found = RunWarnings.FindMonitoringIncomplete("system", noReason);
            Assert.Equal(expected, found);
        }
    }
}
