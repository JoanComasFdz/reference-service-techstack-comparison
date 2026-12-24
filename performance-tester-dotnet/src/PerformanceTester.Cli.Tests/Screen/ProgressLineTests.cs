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

    [Fact]
    public void Transition_WhenALogLineComesBeforeTheRun_ShouldWriteIt()
    {
        var log = new ScreenCommand.Log("[12:00:00 INF] starting");
        IReadOnlyList<string> expected = ["write: [12:00:00 INF] starting"];

        var step = ProgressLine.Transition(NotStarted, log);
        Assert.Equal(NotStarted, step.State);
        var shown = Shown.DescribeActions(step.Actions);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Transition_WhenTheRunStarts_ShouldBecomeActiveWithNothingShown()
    {
        var start = new ScreenCommand.StartProgress();

        var step = ProgressLine.Transition(NotStarted, start);
        Assert.Equal(ActiveWithoutLine, step.State);
        Assert.Empty(step.Actions);
    }

    [Fact]
    public void Transition_WhenALineIsShownForTheFirstTime_ShouldWriteIt()
    {
        var show = new ScreenCommand.ShowProgress(Progress);
        IReadOnlyList<string> expected = [$"write: {Progress}"];

        var step = ProgressLine.Transition(ActiveWithoutLine, show);
        Assert.Equal(ActiveWithLine, step.State);
        var shown = Shown.DescribeActions(step.Actions);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Transition_WhenAnotherLineIsShown_ShouldReplaceTheOneShown()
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
    public void Transition_WhenALogLineComesWhileALineIsShown_ShouldWriteItAboveTheLine()
    {
        var log = new ScreenCommand.Log("[12:00:01 INF] publishing");
        IReadOnlyList<string> expected = ["erase", "write: [12:00:01 INF] publishing", $"write: {Progress}"];

        var step = ProgressLine.Transition(ActiveWithLine, log);
        Assert.Equal(ActiveWithLine, step.State);
        var shown = Shown.DescribeActions(step.Actions);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Transition_WhenLinesArePrintedWhileALineIsShown_ShouldWriteThemAboveTheLine()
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
    public void Transition_WhenTheLineIsHidden_ShouldEraseIt()
    {
        var hide = new ScreenCommand.HideProgress();
        IReadOnlyList<string> expected = ["erase"];

        var step = ProgressLine.Transition(ActiveWithLine, hide);
        Assert.Equal(ActiveWithoutLine, step.State);
        var shown = Shown.DescribeActions(step.Actions);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Transition_WhenNothingIsShownAndTheLineIsHidden_ShouldDoNothing()
    {
        var hide = new ScreenCommand.HideProgress();

        var step = ProgressLine.Transition(ActiveWithoutLine, hide);
        Assert.Equal(ActiveWithoutLine, step.State);
        Assert.Empty(step.Actions);
    }

    [Fact]
    public void Transition_WhenTheRunStopsWithALineShown_ShouldEraseItAndStop()
    {
        var stop = new ScreenCommand.StopProgress();
        IReadOnlyList<string> expected = ["erase"];

        var step = ProgressLine.Transition(ActiveWithLine, stop);
        Assert.Equal(Stopped, step.State);
        var shown = Shown.DescribeActions(step.Actions);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Transition_WhenALineIsShownAfterTheRunStopped_ShouldDoNothing()
    {
        var show = new ScreenCommand.ShowProgress(Progress);

        var step = ProgressLine.Transition(Stopped, show);
        Assert.Equal(Stopped, step.State);
        Assert.Empty(step.Actions);
    }

    [Fact]
    public void Transition_WhenTheRunStartsAgainAfterItStopped_ShouldStayStopped()
    {
        var start = new ScreenCommand.StartProgress();

        var step = ProgressLine.Transition(Stopped, start);
        Assert.Equal(Stopped, step.State);
        Assert.Empty(step.Actions);
    }

    [Fact]
    public void Transition_WhenALineIsShownBeforeTheRunStarted_ShouldDoNothing()
    {
        var show = new ScreenCommand.ShowProgress(Progress);

        var step = ProgressLine.Transition(NotStarted, show);
        Assert.Equal(NotStarted, step.State);
        Assert.Empty(step.Actions);
    }
}
