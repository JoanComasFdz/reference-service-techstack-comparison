using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// The console the CLI writes to: the commands' lines, the log's lines and the test run's progress line, one at a
/// time. Shell: <see cref="ProgressLine.Transition"/> decides, this class writes.
/// </summary>
/// <remarks>
/// One instance for the whole process, shared by the log's sink (<see cref="ProgressAwareConsoleSink"/>, which writes
/// from any thread) and the commands, so the progress line stays at the bottom whoever writes.
/// </remarks>
internal sealed class ConsoleScreen
{
    // ANSI: cursor up one line, then clear that whole line.
    private const string CursorUp = "\x1b[1A";
    private const string ClearLine = "\x1b[2K";

    private readonly Lock _lock = new();
    private ProgressLineState _state = new ProgressLineState.NotStarted();

    /// <summary>Writes the command's <paramref name="lines"/>.</summary>
    public void Print(IReadOnlyList<ConsoleLine> lines)
    {
        var print = new ScreenCommand.Print(lines);
        Apply(print);
    }

    /// <summary>
    /// Writes <paramref name="lines"/> to standard error, for what the user must see even when standard output is
    /// redirected: that the log is incomplete.
    /// </summary>
    public void PrintToStandardError(IReadOnlyList<ConsoleLine> lines)
    {
        lock (_lock)
        {
            foreach (var line in lines)
            {
                Write(Console.Error, line);
            }
        }
    }

    /// <summary>Writes a formatted log line.</summary>
    public void Log(string message)
    {
        var log = new ScreenCommand.Log(message);
        Apply(log);
    }

    /// <summary>Carries out <paramref name="command"/>: moves the progress line on and writes what it decided.</summary>
    public void Apply(ScreenCommand command)
    {
        lock (_lock)
        {
            var step = ProgressLine.Transition(_state, command);
            _state = step.State;
            foreach (var action in step.Actions)
            {
                action.Match(
                    erase => EraseLastLine(),
                    write => Write(Console.Out, write.Line));
            }
        }
    }

    private static void EraseLastLine()
    {
        Console.Write(CursorUp);
        Console.Write(ClearLine);
    }

    private static void Write(TextWriter writer, ConsoleLine line)
    {
        foreach (var part in line.Parts)
        {
            part.Color.Tap(color => Console.ForegroundColor = color);
            writer.Write(part.Text);
            part.Color.Tap(_ => Console.ResetColor());
        }

        writer.WriteLine();
    }
}
