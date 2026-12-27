using System.Reflection;
using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>
/// The performance-tester CLI in the terminal: the user runs it, waits until it finishes, and reads what it showed.
/// One class per part of its output the user reads.
/// </summary>
public sealed class PerformanceTesterCli : IAsyncDisposable
{
    private static readonly string s_cliPath = typeof(PerformanceTesterCli).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "PerformanceTesterCliPath").Value!;

    // `dotnet test` tells its test host where the dotnet it runs on is.
    private static readonly string s_dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";

    private readonly string _currentFolder;
    private readonly IReadOnlyDictionary<string, string> _environment;
    private readonly ITestOutputHelper _output;
    private CliRun? _run;

    internal PerformanceTesterCli(string currentFolder, IReadOnlyDictionary<string, string> environment, ITestOutputHelper output)
    {
        _currentFolder = currentFolder;
        _environment = environment;
        _output = output;
        Help = new Help(this);
        ConfigurationTable = new ConfigurationTable(this);
        ResultsTable = new ResultsTable(this);
        Messages = new Messages(this);
        Exit = new Exit(this);
    }

    /// <summary>The help a command (or the tool) prints for <c>--help</c>.</summary>
    public Help Help { get; }

    /// <summary>"=== Performance Test Configuration ===": what <c>test</c> is about to run.</summary>
    public ConfigurationTable ConfigurationTable { get; }

    /// <summary>"=== Test Results ===": what <c>test</c> measured.</summary>
    public ResultsTable ResultsTable { get; }

    /// <summary>The [OK], [WARN] and [ERROR] lines.</summary>
    public Messages Messages { get; }

    /// <summary>How the CLI ended: its exit code.</summary>
    public Exit Exit { get; }

    /// <summary>Types <c>performance-tester &lt;command&gt; &lt;options&gt;</c> and presses Enter.</summary>
    public Task RunAsync(Command command, params Option[] options)
    {
        IEnumerable<string> arguments = [command.ToShownText(), .. options.SelectMany(option => option.ToArguments())];
        return StartAsync(arguments);
    }

    /// <summary>Types <c>performance-tester &lt;options&gt;</c>, with no command, and presses Enter.</summary>
    public Task RunAsync(params Option[] options)
    {
        var arguments = options.SelectMany(option => option.ToArguments());
        return StartAsync(arguments);
    }

    /// <summary>Waits until the CLI exits and the prompt is back.</summary>
    public Task WaitUntilFinishedAsync() =>
        (_run ?? throw new InvalidOperationException("The CLI wasn't run.")).WaitUntilFinishedAsync();

    /// <summary>
    /// Waits until the progress shows the read API test running ("API Testing: …"): Setup, the warmup and the event
    /// test are done, so Teardown has connections to close.
    /// </summary>
    public Task WaitUntilTheApiTestRunsAsync() =>
        (_run ?? throw new InvalidOperationException("The CLI wasn't run.")).WaitUntilShownAsync("API Testing:");

    /// <summary>Presses Ctrl+C in the terminal. It only sends a signal, so it isn't async: wait for the CLI to end.</summary>
    public void PressCtrlC() =>
        (_run ?? throw new InvalidOperationException("The CLI wasn't run.")).Interrupt();

    private async Task StartAsync(IEnumerable<string> arguments)
    {
        if (_run is not null)
        {
            await _run.DisposeAsync();
        }

        _run = CliRun.Start(s_dotnet, s_cliPath, arguments, _currentFolder, _environment, _output);
    }

    /// <summary>
    /// The run the parts read: the latest, once it has finished. Snapshots don't wait: a scenario waits until the CLI
    /// finished before it reads.
    /// </summary>
    internal CliRun ReadFinishedRun()
    {
        return _run is { HasFinished: true } run
            ? run
            : throw new InvalidOperationException("Read before the CLI finished: wait with WaitUntilFinishedAsync() first.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_run is not null)
        {
            await _run.DisposeAsync();
        }
    }
}
