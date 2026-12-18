using System.CommandLine;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Hosting;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Comparing;

/// <summary>
/// The <c>compare</c> command: writes one comparison of every test report in a results folder.
/// </summary>
/// <remarks>
/// Shell: gathers the folder, parses it (it must exist), then either shows why it was rejected or compares in a host
/// built with Reporting only: comparing never touches RabbitMQ or PostgreSQL.
/// </remarks>
internal sealed class CompareCommand : Command
{
    private readonly Option<string> _folder = new("--folder", "-f")
    {
        DefaultValueFactory = _ => "./test-results",
        Description = "Folder containing test result JSON files"
    };

    private readonly CommandHost _host;
    private readonly ConsoleScreen _screen;

    public CompareCommand(CommandHost host, ConsoleScreen screen)
        : base("compare", "Generate comparison report from test results")
    {
        _host = host;
        _screen = screen;
        Options.Add(_folder);
        SetAction(RunAsync);
    }

    private async Task<int> RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        // The option has a default, so it always has a value; it comes from outside, so it is cleaned where it enters.
        var typed = parseResult.GetValue(_folder)!;
        var cleaned = ControlCharacters.Clean(typed);
        var folder = ResultsSourceFolder.Parse(cleaned);
        var exitCode = await folder.Match(
            success => CompareAsync(success.Value, cancellationToken),
            failure => RejectedAsync(failure.Error));
        return (int)exitCode;
    }

    private Task<ExitCode> CompareAsync(ResultsSourceFolder folder, CancellationToken cancellationToken) =>
        _host.RunAsync<ComparisonRunner>(
            services => services.AddComparisonRunner(),
            runner => runner.RunAsync(folder, cancellationToken),
            cancellationToken);

    private Task<ExitCode> RejectedAsync(string reason)
    {
        var ending = CompareOutput.Rejected(reason);
        _screen.Print(ending.Lines);
        return Task.FromResult(ending.ExitCode);
    }
}
