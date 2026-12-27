using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Logging;

/// <summary>
/// The first time the log couldn't be written, if it happened: Serilog reports a sink that fails through its
/// <c>SelfLog</c>, and keeps running without the line. Shell: written from any thread that logs.
/// </summary>
internal sealed class LogWriteFailures
{
    private readonly Lock _lock = new();
    private Option<string> _first = new Option<string>.None();

    /// <summary>The first failure Serilog reported, or closing the log reported; later ones say no more.</summary>
    public Option<string> First
    {
        get
        {
            lock (_lock)
            {
                return _first;
            }
        }
    }

    /// <summary>Keeps <paramref name="message"/> if it is the first failure.</summary>
    public void Record(string message)
    {
        lock (_lock)
        {
            _first = _first.Match<Option<string>>(
                some => some,
                none => new Option<string>.Some(message));
        }
    }
}
