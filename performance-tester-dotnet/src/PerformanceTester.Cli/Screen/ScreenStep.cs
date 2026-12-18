namespace PerformanceTester.Cli.Screen;

/// <summary>
/// The outcome of a <see cref="ScreenCommand"/>: the progress line's next state, and what to do to the console.
/// </summary>
internal sealed record ScreenStep(ProgressLineState State, IReadOnlyList<ScreenAction> Actions);
