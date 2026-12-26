using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>The results as shown: every row's text, and the numbers a scenario checks.</summary>
public sealed record ResultsTableSnapshot(
    IReadOnlyDictionary<string, string> Shown,
    Option<double> PublishThroughput,
    Option<double> ConsumeThroughput,
    Option<double> ApiThroughput,
    Option<double> SuccessRate);
