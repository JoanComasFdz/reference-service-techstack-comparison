using System.Globalization;
using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>How the CLI ends, as the shell sees it: its exit code.</summary>
[Union]
public partial record ExitStatus
{
    /// <summary>0: the command did what it was asked.</summary>
    public partial record Success;

    /// <summary>1: the input, the configuration or the folder to compare was rejected.</summary>
    public partial record Rejected;

    /// <summary>3: a phase of the performance test failed.</summary>
    public partial record TestFailed;

    /// <summary>4: the run finished and saved its reports, but an API load test was aborted.</summary>
    public partial record Partial;

    /// <summary>130: the user pressed Ctrl+C.</summary>
    public partial record Cancelled;

    public partial record Unlisted(int Code);

    /// <summary>The only place the exit codes live.</summary>
    public int ToCode() => Match(
        success => 0,
        rejected => 1,
        testFailed => 3,
        partial => 4,
        cancelled => 130,
        unlisted => unlisted.Code);

    public string ToShownText() => ToCode().ToString(CultureInfo.InvariantCulture);

    private static readonly ExitStatus[] s_known = [new Success(), new Rejected(), new TestFailed(), new Partial(), new Cancelled()];

    public static ExitStatus Read(int code)
    {
        var unlisted = new Unlisted(code);
        return s_known
            .Where(status => status.ToCode() == code)
            .DefaultIfEmpty(unlisted)
            .First();
    }
}
