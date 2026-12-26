namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>How the CLI ended, as the shell sees it (<c>echo $?</c>).</summary>
public sealed class Exit
{
    private readonly PerformanceTesterCli _cli;

    internal Exit(PerformanceTesterCli cli) => _cli = cli;

    public ExitSnapshot Read()
    {
        var exitCode = _cli.ReadFinishedRun().ExitCode;
        var status = ExitStatus.Read(exitCode);
        var snapshot = new ExitSnapshot(status);
        return snapshot;
    }
}
