using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The test command's options as the user typed them (or their defaults), before they are parsed. Text is already
/// cleaned of control characters.
/// </summary>
/// <param name="RabbitMqContainer">The container <c>--rabbitmq-container</c> names; none: the configuration's.</param>
/// <param name="WarmupFixed">Whether <c>--warmup-fixed</c> was given: the warmup always runs to its limits.</param>
/// <param name="Profile">
/// The text of the file <c>--profile</c> names, or why it couldn't be read; none: the reference service's profile.
/// </param>
/// <param name="PostgresContainer">The container <c>--postgres-container</c> names; none: the configuration's.</param>
internal sealed record TestOptionValues(
    int Events,
    string ApiDuration,
    int ApiWorkers,
    int Port,
    Option<string> Database,
    string ResultsFolder,
    int WarmupEvents,
    int WarmupApiCalls,
    bool WarmupFixed,
    string InactivityTimeout,
    string WarmupInactivityTimeout,
    Option<string> RabbitMqContainer,
    Option<string> PostgresContainer,
    int MaxApiFailures,
    Option<Result<string, string>> Profile);
