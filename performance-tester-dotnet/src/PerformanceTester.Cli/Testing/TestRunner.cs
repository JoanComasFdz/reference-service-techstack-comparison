using Microsoft.Extensions.Logging;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Progress;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// Runs a test and shows it: the settings, the progress line while it runs, then the results or why it stopped.
/// Shell: the pure <see cref="TestOutput"/> and <see cref="ProgressBar"/> decide what to write.
/// </summary>
internal sealed class TestRunner
{
    private readonly Orchestrator _orchestrator;
    private readonly ConsoleScreen _screen;
    private readonly ILogger<TestRunner> _logger;

    public TestRunner(Orchestrator orchestrator, ConsoleScreen screen, ILogger<TestRunner> logger)
    {
        _orchestrator = orchestrator;
        _screen = screen;
        _logger = logger;
    }

    /// <summary>Runs the test <paramref name="config"/> describes; returns how the CLI ends.</summary>
    public async Task<ExitCode> RunAsync(TestConfiguration config, CancellationToken cancellationToken)
    {
        var configuration = TestOutput.Configuration(config);
        _screen.Print(configuration);
        var start = new ScreenCommand.StartProgress();
        _screen.Apply(start);
        TestOutcome outcome;
        try
        {
            outcome = await MeasureAsync(config, cancellationToken);
        }
        finally
        {
            // Whatever ended the run, the progress line goes before anything else is written.
            var stop = new ScreenCommand.StopProgress();
            _screen.Apply(stop);
        }

        var ending = TestOutput.Ending(outcome, config);
        _screen.Print(ending.Lines);
        outcome.Match(
            measured => { },
            failed => _logger.LogError("Test failed in {Phase}: {Message}", failed.Error.Phase, failed.Error.Message),
            cancelled => { });
        return ending.ExitCode;
    }

    /// <summary>
    /// The run, as an outcome. Cancelling throws out of the orchestrator (after its teardown): caught here, once, as
    /// <see cref="TestOutcome.Cancelled"/>.
    /// </summary>
    private async Task<TestOutcome> MeasureAsync(TestConfiguration config, CancellationToken cancellationToken)
    {
        try
        {
            var run = await _orchestrator.RunAsync(config, ShowProgress, cancellationToken);
            return run.Match<TestOutcome>(
                report => new TestOutcome.Measured(report.Value),
                failure => new TestOutcome.Failed(failure.Error));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new TestOutcome.Cancelled();
        }
    }

    private void ShowProgress(TestRunProgress progress)
    {
        var command = ProgressBar.For(progress);
        command.Match(
            some => _screen.Apply(some.Value),
            none => { });
    }
}
