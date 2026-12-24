using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Tests.Screen;

public sealed class ProgressLineTests
{
    private const string Progress = "  Event Processing: ██████████░░░░░░░░░░  5,000/10,000 events";

    private static readonly ProgressLineState NotStarted = new ProgressLineState.NotStarted();

    private static readonly ProgressLineState Stopped = new ProgressLineState.Stopped();

    private static readonly Option<string> NothingShown = new Option<string>.None();

    private static readonly Option<string> ProgressShown = new Option<string>.Some(Progress);

    private static readonly ProgressLineState ActiveWithoutLine = new ProgressLineState.Active(NothingShown);

    private static readonly ProgressLineState ActiveWithLine = new ProgressLineState.Active(ProgressShown);

    public sealed class Transition
    {
        [Fact]
        public void ALogLineComesBeforeTheRun_WritesIt()
        {
            var log = new ScreenCommand.Log("[12:00:00 INF] starting");
            IReadOnlyList<string> expected = ["write: [12:00:00 INF] starting"];

            var step = ProgressLine.Transition(NotStarted, log);
            Assert.Equal(NotStarted, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void TheRunStarts_BecomesActiveWithNothingShown()
        {
            var start = new ScreenCommand.StartProgress();

            var step = ProgressLine.Transition(NotStarted, start);
            Assert.Equal(ActiveWithoutLine, step.State);
            Assert.Empty(step.Actions);
        }

        [Fact]
        public void ALineIsShownForTheFirstTime_WritesIt()
        {
            var show = new ScreenCommand.ShowProgress(Progress);
            IReadOnlyList<string> expected = [$"write: {Progress}"];

            var step = ProgressLine.Transition(ActiveWithoutLine, show);
            Assert.Equal(ActiveWithLine, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void AnotherLineIsShown_ReplacesTheOneShown()
        {
            var next = "  Event Processing: ████████████████░░░░  8,000/10,000 events";
            var show = new ScreenCommand.ShowProgress(next);
            var nextShown = new Option<string>.Some(next);
            var expectedState = new ProgressLineState.Active(nextShown);
            IReadOnlyList<string> expected = ["erase", $"write: {next}"];

            var step = ProgressLine.Transition(ActiveWithLine, show);
            Assert.Equal(expectedState, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void ALogLineComesWhileALineIsShown_WritesItAboveTheLine()
        {
            var log = new ScreenCommand.Log("[12:00:01 INF] publishing");
            IReadOnlyList<string> expected = ["erase", "write: [12:00:01 INF] publishing", $"write: {Progress}"];

            var step = ProgressLine.Transition(ActiveWithLine, log);
            Assert.Equal(ActiveWithLine, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void LinesArePrintedWhileALineIsShown_WritesThemAboveTheLine()
        {
            var warning = ConsoleLines.FormatWarning("careful");
            IReadOnlyList<ConsoleLine> lines = [ConsoleLines.Blank, warning];
            var print = new ScreenCommand.Print(lines);
            IReadOnlyList<string> expected = ["erase", "write: ", "write: {Yellow:[WARN] careful}", $"write: {Progress}"];

            var step = ProgressLine.Transition(ActiveWithLine, print);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void TheLineIsHidden_ErasesIt()
        {
            var hide = new ScreenCommand.HideProgress();
            IReadOnlyList<string> expected = ["erase"];

            var step = ProgressLine.Transition(ActiveWithLine, hide);
            Assert.Equal(ActiveWithoutLine, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void NothingIsShownAndTheLineIsHidden_DoesNothing()
        {
            var hide = new ScreenCommand.HideProgress();

            var step = ProgressLine.Transition(ActiveWithoutLine, hide);
            Assert.Equal(ActiveWithoutLine, step.State);
            Assert.Empty(step.Actions);
        }

        [Fact]
        public void TheRunStopsWithALineShown_ErasesItAndStops()
        {
            var stop = new ScreenCommand.StopProgress();
            IReadOnlyList<string> expected = ["erase"];

            var step = ProgressLine.Transition(ActiveWithLine, stop);
            Assert.Equal(Stopped, step.State);
            var shown = Shown.DescribeActions(step.Actions);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void ALineIsShownAfterTheRunStopped_DoesNothing()
        {
            var show = new ScreenCommand.ShowProgress(Progress);

            var step = ProgressLine.Transition(Stopped, show);
            Assert.Equal(Stopped, step.State);
            Assert.Empty(step.Actions);
        }

        [Fact]
        public void TheRunStartsAgainAfterItStopped_StaysStopped()
        {
            var start = new ScreenCommand.StartProgress();

            var step = ProgressLine.Transition(Stopped, start);
            Assert.Equal(Stopped, step.State);
            Assert.Empty(step.Actions);
        }

        [Fact]
        public void ALineIsShownBeforeTheRunStarted_DoesNothing()
        {
            var show = new ScreenCommand.ShowProgress(Progress);

            var step = ProgressLine.Transition(NotStarted, show);
            Assert.Equal(NotStarted, step.State);
            Assert.Empty(step.Actions);
        }
    }
}
