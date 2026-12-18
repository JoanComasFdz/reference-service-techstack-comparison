using Dunet;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// What <see cref="ConsoleScreen"/> does to the console, as <see cref="ProgressLine.Transition"/> decided.
/// </summary>
[Union]
internal partial record ScreenAction
{
    /// <summary>Moves the cursor up one line and clears it: removes the progress line written last.</summary>
    partial record EraseLastLine;

    /// <summary>Writes <paramref name="Line"/> and a line break.</summary>
    partial record Write(ConsoleLine Line);
}
