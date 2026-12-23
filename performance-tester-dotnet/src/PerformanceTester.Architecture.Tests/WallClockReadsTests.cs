namespace PerformanceTester.Architecture.Tests;

public sealed class WallClockReadsTests
{
    [Fact]
    public void OnlyLabelsReadTheSystemClock()
    {
        var files = SourceFiles.UnderSrcWithText();

        var unexpected = WallClockReads.Unexpected(files);
        var listed = string.Join(Environment.NewLine, unexpected);
        Assert.True(
            unexpected.Count == 0,
            $"Read the time with RunClock.UtcNow, which a system clock step can't move (project-rules.md, Culture and time):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void OnlyTheClockUsesAStopwatch()
    {
        var files = SourceFiles.UnderSrcWithText();

        var unexpected = WallClockReads.UnexpectedStopwatches(files);
        var listed = string.Join(Environment.NewLine, unexpected);
        Assert.True(
            unexpected.Count == 0,
            $"Time a duration as the difference of two RunClock.UtcNow readings, the one clock for measurements (project-rules.md, Culture and time):{Environment.NewLine}{listed}");
    }

    [Theory]
    [InlineData("var stopwatch = Stopwatch.StartNew();")]
    [InlineData("var started = Stopwatch.GetTimestamp();")]
    public void ASliceStartingAStopwatchIsListed(string line)
    {
        IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.EventPublishing/EventPublisher.cs", line)];
        IReadOnlyList<string> expected = ["PerformanceTester.EventPublishing/EventPublisher.cs"];

        var unexpected = WallClockReads.UnexpectedStopwatches(files);
        Assert.Equal(expected, unexpected);
    }

    [Fact]
    public void TheClockStartingAStopwatchIsNotListed()
    {
        IReadOnlyList<(string Path, string Text)> files = [(WallClockReads.Clock, "private static readonly long StartedTimestamp = Stopwatch.GetTimestamp();")];

        var unexpected = WallClockReads.UnexpectedStopwatches(files);
        Assert.Empty(unexpected);
    }

    [Fact]
    public void AnAllowedFileExists()
    {
        var missing = WallClockReads.Allowed.Where(path => !SourceFiles.Exists(path)).ToList();
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("var now = DateTime.UtcNow;")]
    [InlineData("var now = DateTimeOffset.UtcNow;")]
    [InlineData("var now = DateTime.Now;")]
    [InlineData("var now = DateTimeOffset.Now;")]
    public void ASliceReadingTheSystemClockIsListed(string line)
    {
        IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring/ProcessMonitor.cs", line)];
        IReadOnlyList<string> expected = ["PerformanceTester.ProcessMonitoring/ProcessMonitor.cs"];

        var unexpected = WallClockReads.Unexpected(files);
        Assert.Equal(expected, unexpected);
    }

    [Fact]
    public void ASliceReadingTheRunClockIsNotListed()
    {
        IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring/ProcessMonitor.cs", "var now = RunClock.UtcNow;")];

        var unexpected = WallClockReads.Unexpected(files);
        Assert.Empty(unexpected);
    }

    [Fact]
    public void ATestReadingTheSystemClockIsNotListed()
    {
        IReadOnlyList<(string Path, string Text)> files = [("PerformanceTester.ProcessMonitoring.Tests/SamplerTests.cs", "var now = DateTime.UtcNow;")];

        var unexpected = WallClockReads.Unexpected(files);
        Assert.Empty(unexpected);
    }
}
