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
            notStarted => DecideBeforeTheRun(notStarted, command),
            active => DecideWhileActive(active, command),
            stopped => DecideAfterTheRun(stopped, command));

    private static ScreenStep DecideBeforeTheRun(ProgressLineState.NotStarted notStarted, ScreenCommand command) =>
        command.Match(
            print => Write(notStarted, print.Lines),
            log => LogWithoutProgress(notStarted, log.Message),
            startProgress => Start(),
            showProgress => KeepState(notStarted),
            hideProgress => KeepState(notStarted),
            stopProgress => KeepState(notStarted));

    private static ScreenStep DecideAfterTheRun(ProgressLineState.Stopped stopped, ScreenCommand command) =>
        command.Match(
            print => Write(stopped, print.Lines),
            log => LogWithoutProgress(stopped, log.Message),
            startProgress => KeepState(stopped),
            showProgress => KeepState(stopped),
            hideProgress => KeepState(stopped),
            stopProgress => KeepState(stopped));

    private static ScreenStep DecideWhileActive(ProgressLineState.Active active, ScreenCommand command) =>
        command.Match(
            print => WriteAbove(active, print.Lines),
            log => LogAbove(active, log.Message),
            startProgress => KeepState(active),
            showProgress => Show(active, showProgress.Line),
            hideProgress => Hide(active),
            stopProgress => Stop(active));

    private static ScreenStep Start()
    {
        var none = new Option<string>.None();
        var active = new ProgressLineState.Active(none);
        return MoveTo(active);
    }

    private static ScreenStep LogWithoutProgress(ProgressLineState state, string message)
    {
        var line = ConsoleLines.FormatPlain(message);
        IReadOnlyList<ConsoleLine> lines = [line];
        return Write(state, lines);
    }

    private static ScreenStep LogAbove(ProgressLineState.Active active, string message)
    {
        var line = ConsoleLines.FormatPlain(message);
        IReadOnlyList<ConsoleLine> lines = [line];
        return WriteAbove(active, lines);
    }

    /// <summary><paramref name="lines"/> written above the progress line shown, if any.</summary>
    private static ScreenStep WriteAbove(ProgressLineState.Active active, IReadOnlyList<ConsoleLine> lines) =>
        active.Shown.Match(
            shown => WriteAboveShown(active, lines, shown.Value),
            none => Write(active, lines));

    private static ScreenStep WriteAboveShown(ProgressLineState.Active active, IReadOnlyList<ConsoleLine> lines, string shown)
    {
        var progress = ConsoleLines.FormatPlain(shown);
        var rewritten = new ScreenAction.Write(progress);
        var writes = ToWrites(lines);
        IReadOnlyList<ScreenAction> actions = [Erase, .. writes, rewritten];
        return new ScreenStep(active, actions);
    }

    private static ScreenStep Show(ProgressLineState.Active active, string line)
    {
        var shown = new Option<string>.Some(line);
        var next = new ProgressLineState.Active(shown);
        var progress = ConsoleLines.FormatPlain(line);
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

    private static ScreenStep Write(ProgressLineState state, IReadOnlyList<ConsoleLine> lines)
    {
        var writes = ToWrites(lines);
        return new ScreenStep(state, writes);
    }

    private static IReadOnlyList<ScreenAction> ToWrites(IReadOnlyList<ConsoleLine> lines) =>
        lines.Select(line => (ScreenAction)new ScreenAction.Write(line)).ToList();

    private static ScreenStep KeepState(ProgressLineState state) => MoveTo(state);

    private static ScreenStep MoveTo(ProgressLineState state)
    {
        IReadOnlyList<ScreenAction> none = [];
        return new ScreenStep(state, none);
    }
}
