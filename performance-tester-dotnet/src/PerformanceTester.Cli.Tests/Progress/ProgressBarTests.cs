using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Cli.Progress;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests.Progress;

public sealed class ProgressBarTests
{
    private static readonly EventCount TenThousand = EventCount.Parse(10000).OrThrow();

    private static readonly EventCount ThreeThousand = EventCount.Parse(3000).OrThrow();

    private static readonly EventCount Zero = EventCount.Parse(0).OrThrow();

    private static readonly Option<ScreenCommand> NoChange = new Option<ScreenCommand>.None();

    private static readonly ScreenCommand HideCommand = new ScreenCommand.HideProgress();

    private static readonly Option<ScreenCommand> Hide = new Option<ScreenCommand>.Some(HideCommand);

    public sealed class Render
    {
        [Fact]
        public void EventsAreConsumed_ShowsTheEventLine()
        {
            var consumed = new TestRunProgress.EventsConsumed(ThreeThousand, TenThousand);
            var line = new ScreenCommand.ShowProgress("  Event Processing: ██████░░░░░░░░░░░░░░  3,000/10,000 events");
            var expected = new Option<ScreenCommand>.Some(line);

            var command = ProgressBar.Render(consumed);
            Assert.Equal(expected, command);
        }

        [Fact]
        public void NoEventIsConsumedYet_HidesTheLine()
        {
            var consumed = new TestRunProgress.EventsConsumed(Zero, TenThousand);

            var command = ProgressBar.Render(consumed);
            Assert.Equal(Hide, command);
        }

        [Fact]
        public void EveryEventIsConsumed_HidesTheLine()
        {
            var consumed = new TestRunProgress.EventsConsumed(TenThousand, TenThousand);

            var command = ProgressBar.Render(consumed);
            Assert.Equal(Hide, command);
        }

        [Fact]
        public void RequestsAreCounted_ShowsTheTimeAndTheRequests()
        {
            var thirtySeconds = TimeSpan.FromSeconds(30);
            var elapsed = TimeSpan.FromSeconds(15.04);
            var counted = new TestRunProgress.ApiRequestsCounted(elapsed, thirtySeconds, 1523);
            var line = new ScreenCommand.ShowProgress("  API Testing: ██████████░░░░░░░░░░  15.0/30.0s (1523 req)");
            var expected = new Option<ScreenCommand>.Some(line);

            var command = ProgressBar.Render(counted);
            Assert.Equal(expected, command);
        }

        [Fact]
        public void TheEventOrApiTestStartsCompletesOrFails_HidesTheLine()
        {
            IReadOnlyList<Option<ScreenCommand>> expected = [Hide, Hide, Hide, Hide];

            IReadOnlyList<TestRunProgress> progress =
            [
                new TestRunProgress.PhaseStarted(TestPhase.EventTest, "Publishing"),
                new TestRunProgress.PhaseCompleted(TestPhase.EventTest, "Complete"),
                new TestRunProgress.PhaseStarted(TestPhase.ApiTest, "Running k6"),
                new TestRunProgress.PhaseFailed(TestPhase.ApiTest, "Aborted"),
            ];
            var commands = progress.Select(ProgressBar.Render).ToList();
            Assert.Equal(expected, commands);
        }

        [Fact]
        public void AnotherPhaseStartsOrCompletes_LeavesTheLine()
        {
            IReadOnlyList<Option<ScreenCommand>> expected = [NoChange, NoChange, NoChange];

            IReadOnlyList<TestRunProgress> progress =
            [
                new TestRunProgress.PhaseStarted(TestPhase.Setup, "Discovering"),
                new TestRunProgress.PhaseCompleted(TestPhase.Warmup, "Warmed up"),
                new TestRunProgress.PhaseStarted(TestPhase.Teardown, "Stopping"),
            ];
            var commands = progress.Select(ProgressBar.Render).ToList();
            Assert.Equal(expected, commands);
        }
    }

    public sealed class FormatEventLine
    {
        [Fact]
        public void UnderAGermanCulture_StillUsesCommasBetweenThousands()
        {
            var expected = "  Event Processing: ██░░░░░░░░░░░░░░░░░░  1,234/12,345 events";

            var line = Cultures.Under(Cultures.German, () => ProgressBar.FormatEventLine(1234, 12345));
            Assert.Equal(expected, line);
        }
    }

    public sealed class FormatRequestLine
    {
        [Fact]
        public void UnderAGermanCulture_StillUsesAPointForDecimals()
        {
            var expected = "  API Testing: █████░░░░░░░░░░░░░░░  2.5/10.0s (12345 req)";

            var line = Cultures.Under(Cultures.German, () => ProgressBar.FormatRequestLine(2.5, 10, 12345));
            Assert.Equal(expected, line);
        }
    }

    public sealed class DrawBar
    {
        [Theory]
        [InlineData(0, 100, 0)]
        [InlineData(50, 100, 10)]
        [InlineData(100, 100, 20)]
        [InlineData(150, 100, 20)]
        [InlineData(5, 0, 0)]
        public void AShareOfTheTotal_FillsThatShareOfTwentyCharacters(double current, double total, int filled)
        {
            var filledPart = new string('█', filled);
            var emptyPart = new string('░', 20 - filled);
            var expected = filledPart + emptyPart;

            var bar = ProgressBar.DrawBar(current, total);
            Assert.Equal(expected, bar);
        }
    }
}
