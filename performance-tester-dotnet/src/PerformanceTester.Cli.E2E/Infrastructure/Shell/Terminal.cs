using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>
/// The user's shell, as one scenario uses it: its environment and its current folder, and the performance-tester
/// CLI the user runs in it. BaseE2E opens it already set up to reach the test containers.
/// </summary>
public sealed class Terminal : IAsyncDisposable
{
    private readonly Dictionary<string, string> _environment;

    internal Terminal(string currentFolder, IReadOnlyDictionary<string, string> environment, ITestOutputHelper output)
    {
        _environment = new Dictionary<string, string>(environment);
        PerformanceTester = new PerformanceTesterCli(currentFolder, _environment, output);
    }

    /// <summary>The performance-tester CLI.</summary>
    public PerformanceTesterCli PerformanceTester { get; }

    /// <summary>
    /// <c>export NAME=value</c>: every later command sees it. It changes the shell, not a process, so it isn't async.
    /// </summary>
    public void Export(EnvironmentVariable variable, string value)
    {
        _environment[variable.ToShownText()] = value;
    }

    public ValueTask DisposeAsync() => PerformanceTester.DisposeAsync();
}
