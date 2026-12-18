using System.Globalization;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// Serilog's console sink for the CLI: formats a log event with <see cref="Template"/> and writes it through the
/// <see cref="ConsoleScreen"/>, above the progress line. Numbers in log messages are written in the invariant culture.
/// </summary>
internal sealed class ProgressAwareConsoleSink : ILogEventSink
{
    /// <summary>How a log line looks on the console: <c>[13:14:22 INF] message</c>.</summary>
    public const string Template = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";

    private readonly ITextFormatter _formatter = new MessageTemplateTextFormatter(Template, CultureInfo.InvariantCulture);
    private readonly ConsoleScreen _screen;

    public ProgressAwareConsoleSink(ConsoleScreen screen) => _screen = screen;

    public void Emit(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        _formatter.Format(logEvent, writer);
        var message = writer.ToString().TrimEnd();
        _screen.Log(message);
    }
}
