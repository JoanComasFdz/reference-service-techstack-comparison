using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// The progress line's state machine: one line kept at the bottom of the console while log lines and the command's
/// lines scroll above it. Pure.
/// </summary>
/// <remarks>
/// A line written while a progress line is shown goes above it: the progress line is erased, the line written, and
/// the progress line written again. Showing another progress line replaces the one shown. Commands that don't apply
/// in a state (showing before the run started or after it stopped, starting twice) change nothing.
/// </remarks>
internal static class ProgressLine
{
    private static readonly ScreenAction Erase = new ScreenAction.EraseLastLine();

    /// <summary>The next state, and what to do to the console, when <paramref name="command"/> comes in <paramref name="state"/>.</summary>
    public static ScreenStep Transition(ProgressLineState state, ScreenCommand command) =>
        state.Match(
            notStarted => BeforeTheRun(notStarted, command),
            active => WhileActive(active, command),
            stopped => AfterTheRun(stopped, command));

    private static ScreenStep BeforeTheRun(ProgressLineState.NotStarted notStarted, ScreenCommand command) =>
        command.Match(
            print => Written(notStarted, print.Lines),
            log => LogWithoutProgress(notStarted, log.Message),
            startProgress => Started(),
            showProgress => NoChange(notStarted),
            hideProgress => NoChange(notStarted),
            stopProgress => NoChange(notStarted));

    private static ScreenStep AfterTheRun(ProgressLineState.Stopped stopped, ScreenCommand command) =>
        command.Match(
            print => Written(stopped, print.Lines),
            log => LogWithoutProgress(stopped, log.Message),
            startProgress => NoChange(stopped),
            showProgress => NoChange(stopped),
            hideProgress => NoChange(stopped),
            stopProgress => NoChange(stopped));

    private static ScreenStep WhileActive(ProgressLineState.Active active, ScreenCommand command) =>
        command.Match(
            print => Above(active, print.Lines),
            log => LogAbove(active, log.Message),
            startProgress => NoChange(active),
            showProgress => Show(active, showProgress.Line),
            hideProgress => Hide(active),
            stopProgress => Stop(active));

    private static ScreenStep Started()
    {
        var none = new Option<string>.None();
        var active = new ProgressLineState.Active(none);
        return NoActions(active);
    }

    private static ScreenStep LogWithoutProgress(ProgressLineState state, string message)
    {
        var line = ConsoleLines.Plain(message);
        IReadOnlyList<ConsoleLine> lines = [line];
        return Written(state, lines);
    }

    private static ScreenStep LogAbove(ProgressLineState.Active active, string message)
    {
        var line = ConsoleLines.Plain(message);
        IReadOnlyList<ConsoleLine> lines = [line];
        return Above(active, lines);
    }

    /// <summary><paramref name="lines"/> written above the progress line shown, if any.</summary>
    private static ScreenStep Above(ProgressLineState.Active active, IReadOnlyList<ConsoleLine> lines) =>
        active.Shown.Match(
            shown => AboveShown(active, lines, shown.Value),
            none => Written(active, lines));

    private static ScreenStep AboveShown(ProgressLineState.Active active, IReadOnlyList<ConsoleLine> lines, string shown)
    {
        var progress = ConsoleLines.Plain(shown);
        var rewritten = new ScreenAction.Write(progress);
        var writes = Writes(lines);
        IReadOnlyList<ScreenAction> actions = [Erase, .. writes, rewritten];
        return new ScreenStep(active, actions);
    }

    private static ScreenStep Show(ProgressLineState.Active active, string line)
    {
        var shown = new Option<string>.Some(line);
        var next = new ProgressLineState.Active(shown);
        var progress = ConsoleLines.Plain(line);
        var write = new ScreenAction.Write(progress);
        IReadOnlyList<ScreenAction> actions = active.Shown.Match<IReadOnlyList<ScreenAction>>(
            some => [Erase, write],
            none => [write]);
        return new ScreenStep(next, actions);
    }

    private static ScreenStep Hide(ProgressLineState.Active active)
    {
        var none = new Option<string>.None();
        var next = new ProgressLineState.Active(none);
        var erase = EraseShown(active);
        return new ScreenStep(next, erase);
    }

    private static ScreenStep Stop(ProgressLineState.Active active)
    {
        var stopped = new ProgressLineState.Stopped();
        var erase = EraseShown(active);
        return new ScreenStep(stopped, erase);
    }

    private static IReadOnlyList<ScreenAction> EraseShown(ProgressLineState.Active active) =>
        active.Shown.Match<IReadOnlyList<ScreenAction>>(
            some => [Erase],
            none => []);

    private static ScreenStep Written(ProgressLineState state, IReadOnlyList<ConsoleLine> lines)
    {
        var writes = Writes(lines);
        return new ScreenStep(state, writes);
    }

    private static IReadOnlyList<ScreenAction> Writes(IReadOnlyList<ConsoleLine> lines) =>
        lines.Select(line => (ScreenAction)new ScreenAction.Write(line)).ToList();

    private static ScreenStep NoChange(ProgressLineState state) => NoActions(state);

    private static ScreenStep NoActions(ProgressLineState state)
    {
        IReadOnlyList<ScreenAction> none = [];
        return new ScreenStep(state, none);
    }
}
