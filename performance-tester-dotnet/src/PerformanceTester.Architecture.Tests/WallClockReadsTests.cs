namespace PerformanceTester.Architecture.Tests;

public sealed class WallClockReadsTests
{
    [Fact]
    public void TheTestersSources_ReadTheSystemClockOnlyForLabels()
    {
        var files = SourceFiles.ReadUnderSrc();

        var unexpected = WallClockReads.FindUnexpected(files);
        var listed = string.Join(Environment.NewLine, unexpected);
        Assert.True(
            unexpected.Count == 0,
            $"Read the time with RunClock.UtcNow, which a system clock step can't move (project-rules.md, Culture and time):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void TheTestersSources_UseAStopwatchOnlyInTheClock()
    {
        var files = SourceFiles.ReadUnderSrc();

        var unexpected = WallClockReads.FindUnexpectedStopwatches(files);
        var listed = string.Join(Environment.NewLine, unexpected);
        Assert.True(
            unexpected.Count == 0,
            $"Time a duration as the difference of two RunClock.UtcNow readings, the one clock for measurements (project-rules.md, Culture and time):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void EachAllowedFile_Exists()
    {
        var missing = WallClockReads.Allowed.Where(path => !SourceFiles.Exists(path)).ToList();
        Assert.Empty(missing);
    }

    public sealed class FindUnexpectedStopwatches
    {
        [Theory]
        [InlineData("var stopwatch = Stopwatch.StartNew();")]
        [InlineData("var started = Stopwatch.GetTimestamp();")]
        public void ASliceStartingAStopwatch_IsListed(string line)
        {
            IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.EventPublishing/EventPublisher.cs", line)];
            IReadOnlyList<string> expected = ["PerformanceTester.EventPublishing/EventPublisher.cs"];

            var unexpected = WallClockReads.FindUnexpectedStopwatches(files);
            Assert.Equal(expected, unexpected);
        }

        [Fact]
        public void TheClockStartingAStopwatch_IsNotListed()
        {
            IReadOnlyList<(string Path, string Text)> files = [(WallClockReads.Clock, "private static readonly long StartedTimestamp = Stopwatch.GetTimestamp();")];

            var unexpected = WallClockReads.FindUnexpectedStopwatches(files);
            Assert.Empty(unexpected);
        }
    }

    public sealed class FindUnexpected
    {
        [Theory]
        [InlineData("var now = DateTime.UtcNow;")]
        [InlineData("var now = DateTimeOffset.UtcNow;")]
        [InlineData("var now = DateTime.Now;")]
        [InlineData("var now = DateTimeOffset.Now;")]
        public void ASliceReadingTheSystemClock_IsListed(string line)
        {
            IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring/ProcessMonitor.cs", line)];
            IReadOnlyList<string> expected = ["PerformanceTester.ProcessMonitoring/ProcessMonitor.cs"];

            var unexpected = WallClockReads.FindUnexpected(files);
            Assert.Equal(expected, unexpected);
        }

        [Fact]
        public void ASliceReadingTheRunClock_IsNotListed()
        {
            IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring/ProcessMonitor.cs", "var now = RunClock.UtcNow;")];

            var unexpected = WallClockReads.FindUnexpected(files);
            Assert.Empty(unexpected);
        }

        [Fact]
        public void ATestReadingTheSystemClock_IsNotListed()
        {
            IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring.Tests/SamplerTests.cs", "var now = DateTime.UtcNow;")];

            var unexpected = WallClockReads.FindUnexpected(files);
            Assert.Empty(unexpected);
        }
    }
}
