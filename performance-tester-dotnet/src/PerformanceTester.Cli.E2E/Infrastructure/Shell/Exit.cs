namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>How the CLI ended, as the shell sees it (<c>echo $?</c>).</summary>
public sealed class Exit
{
    private readonly Func<CliRun> _run;

    internal Exit(Func<CliRun> run) => _run = run;

    public Task<ExitSnapshot> ReadAsync()
    {
        var exitCode = _run().ExitCode;
        var status = ExitStatus.Read(exitCode);
        var snapshot = new ExitSnapshot(status);
        return Task.FromResult(snapshot);
    }
}
