using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Cli.Progress;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests.Progress;

public sealed class ProgressBarTests
{
    private static readonly EventCount TenThousand = EventCount.Create(10000).OrThrow();
    private static readonly EventCount ThreeThousand = EventCount.Create(3000).OrThrow();
    private static readonly EventCount Zero = EventCount.Create(0).OrThrow();
    private static readonly Option<ScreenCommand> NoChange = new Option<ScreenCommand>.None();
    private static readonly ScreenCommand HideCommand = new ScreenCommand.HideProgress();
    private static readonly Option<ScreenCommand> Hide = new Option<ScreenCommand>.Some(HideCommand);

    [Fact]
    public void For_WhenEventsAreConsumed_ShouldShowTheEventLine()
    {
        var consumed = new TestRunProgress.EventsConsumed(ThreeThousand, TenThousand);
        var line = new ScreenCommand.ShowProgress("  Event Processing: ██████░░░░░░░░░░░░░░  3,000/10,000 events");
        var expected = new Option<ScreenCommand>.Some(line);

        var command = ProgressBar.For(consumed);
        Assert.Equal(expected, command);
    }

    [Fact]
    public void For_WhenNoEventIsConsumedYet_ShouldHideTheLine()
    {
        var consumed = new TestRunProgress.EventsConsumed(Zero, TenThousand);

        var command = ProgressBar.For(consumed);
        Assert.Equal(Hide, command);
    }

    [Fact]
    public void For_WhenEveryEventIsConsumed_ShouldHideTheLine()
    {
        var consumed = new TestRunProgress.EventsConsumed(TenThousand, TenThousand);

        var command = ProgressBar.For(consumed);
        Assert.Equal(Hide, command);
    }

    [Fact]
    public void For_WhenRequestsAreCounted_ShouldShowTheTimeAndTheRequests()
    {
        var thirtySeconds = TimeSpan.FromSeconds(30);
        var duration = LoadDuration.Parse(thirtySeconds).OrThrow();
        var requests = RequestCount.Parse(1523).OrThrow();
        var elapsed = TimeSpan.FromSeconds(15.04);
        var counted = new TestRunProgress.ApiRequestsCounted(elapsed, duration, requests);
        var line = new ScreenCommand.ShowProgress("  API Load Testing: ██████████░░░░░░░░░░  15.0/30.0s (1523 req)");
        var expected = new Option<ScreenCommand>.Some(line);

        var command = ProgressBar.For(counted);
        Assert.Equal(expected, command);
    }

    [Fact]
    public void For_WhenTheEventOrApiTestStartsCompletesOrFails_ShouldHideTheLine()
    {
        IReadOnlyList<Option<ScreenCommand>> expected = [Hide, Hide, Hide, Hide];

        IReadOnlyList<TestRunProgress> progress =
        [
            new TestRunProgress.PhaseStarted(TestPhase.EventTest, "Publishing"),
            new TestRunProgress.PhaseCompleted(TestPhase.EventTest, "Complete"),
            new TestRunProgress.PhaseStarted(TestPhase.ApiTest, "Running k6"),
            new TestRunProgress.PhaseFailed(TestPhase.ApiTest, "Aborted"),
        ];
        var commands = progress.Select(ProgressBar.For).ToList();
        Assert.Equal(expected, commands);
    }

    [Fact]
    public void For_WhenAnotherPhaseStartsOrCompletes_ShouldLeaveTheLine()
    {
        IReadOnlyList<Option<ScreenCommand>> expected = [NoChange, NoChange, NoChange];

        IReadOnlyList<TestRunProgress> progress =
        [
            new TestRunProgress.PhaseStarted(TestPhase.Setup, "Discovering"),
            new TestRunProgress.PhaseCompleted(TestPhase.Warmup, "Warmed up"),
            new TestRunProgress.PhaseStarted(TestPhase.Teardown, "Stopping"),
        ];
        var commands = progress.Select(ProgressBar.For).ToList();
        Assert.Equal(expected, commands);
    }

    [Fact]
    public void EventLine_UnderAGermanCulture_ShouldStillUseCommasBetweenThousands()
    {
        var expected = "  Event Processing: ██░░░░░░░░░░░░░░░░░░  1,234/12,345 events";

        var line = Cultures.Under(Cultures.German, () => ProgressBar.EventLine(1234, 12345));
        Assert.Equal(expected, line);
    }

    [Fact]
    public void RequestLine_UnderAGermanCulture_ShouldStillUseAPointForDecimals()
    {
        var expected = "  API Load Testing: █████░░░░░░░░░░░░░░░  2.5/10.0s (12345 req)";

        var line = Cultures.Under(Cultures.German, () => ProgressBar.RequestLine(2.5, 10, 12345));
        Assert.Equal(expected, line);
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(50, 100, 10)]
    [InlineData(100, 100, 20)]
    [InlineData(150, 100, 20)]
    [InlineData(5, 0, 0)]
    public void Bar_ShouldFillTheShareOfTwentyCharacters(double current, double total, int filled)
    {
        var filledPart = new string('█', filled);
        var emptyPart = new string('░', 20 - filled);
        var expected = filledPart + emptyPart;

        var bar = ProgressBar.Bar(current, total);
        Assert.Equal(expected, bar);
    }
}
