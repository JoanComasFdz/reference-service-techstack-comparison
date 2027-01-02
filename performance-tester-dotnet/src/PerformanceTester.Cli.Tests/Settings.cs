using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests;

/// <summary>
/// The test command's settings with every option at its default (and the one required option, the database), and the
/// configuration's defaults.
/// </summary>
internal static class Settings
{
    private static readonly Functional.Option<string> NotTyped = new Functional.Option<string>.None();

    private static readonly Functional.Option<string> GoDatabase = new Functional.Option<string>.Some("go_db");

    private static readonly Functional.Option<Result<ProfileFile, string>> ReferenceProfile = new Functional.Option<Result<ProfileFile, string>>.None();

    /// <summary>The options as <c>performance-tester test --database go_db</c> sees them.</summary>
    public static readonly TestOptionValues Defaults = new(
        Events: 10000,
        ApiDuration: "30s",
        ApiWorkers: 1,
        Port: 8080,
        Database: GoDatabase,
        ResultsFolder: "./test-results",
        WarmupEvents: 30000,
        WarmupApiCalls: 60000,
        WarmupFixed: false,
        InactivityTimeout: "120s",
        WarmupInactivityTimeout: "30s",
        RabbitMqContainer: NotTyped,
        PostgresContainer: NotTyped,
        MaxApiFailures: 3,
        Profile: ReferenceProfile);

    private static readonly IReadOnlyDictionary<string, string> NoValues = new Dictionary<string, string>();

    // An empty configuration takes every default, which is valid.
    public static readonly AppConfiguration App = AppConfiguration.Parse(NoValues).OrThrow();

    private static readonly Result<AppConfiguration, IReadOnlyList<string>> AppResult = new Result<AppConfiguration, IReadOnlyList<string>>.Success(App);

    /// <summary>The test configuration of <paramref name="typed"/>; every test passes valid options.</summary>
    public static TestConfiguration ParseTest(TestOptionValues typed) => TestOptions.Parse(AppResult, typed).OrThrow().Test;
}
