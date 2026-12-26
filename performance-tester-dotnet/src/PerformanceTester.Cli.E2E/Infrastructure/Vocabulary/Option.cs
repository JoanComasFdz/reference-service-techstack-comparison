using System.Globalization;
using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>
/// An option of the CLI with its value: what the user types after a command, what a command's help lists with its
/// default, and what the configuration table shows.
/// </summary>
[Union]
public partial record Option
{
    public partial record Help;

    public partial record Events(int Count);

    public partial record ApiDuration(TimeSpan Duration);

    public partial record ApiWorkers(int Count);

    public partial record Port(int Number);

    public partial record Database(string Name);

    public partial record ResultsFolder(string Path);

    public partial record WarmupEvents(int Count);

    public partial record WarmupApiCalls(int Count);

    public partial record InactivityTimeout(TimeSpan Duration);

    public partial record WarmupInactivityTimeout(TimeSpan Duration);

    public partial record RabbitMqContainer(Container Container);

    public partial record PostgresContainer(Container Container);

    public partial record MaxApiFailures(int Count);

    public partial record Folder(string Path);

    /// <summary>
    /// An option exactly as typed or shown, value included (<c>--events</c> / <c>-5</c>, or a configuration row the
    /// CLI shows in a form no case reads).
    /// </summary>
    public partial record Unlisted(string Name, string? Value);

    /// <summary>The option's name, the only place the names live.</summary>
    public string ToName() => Match(
        help => "--help",
        events => "--events",
        apiDuration => "--api-duration",
        apiWorkers => "--api-workers",
        port => "--port",
        database => "--database",
        resultsFolder => "--results-folder",
        warmupEvents => "--warmup-events",
        warmupApiCalls => "--warmup-api-calls",
        inactivityTimeout => "--inactivity-timeout",
        warmupInactivityTimeout => "--warmup-inactivity-timeout",
        rabbitMqContainer => "--rabbitmq-container",
        postgresContainer => "--postgres-container",
        maxApiFailures => "--max-api-failures",
        folder => "--folder",
        unlisted => unlisted.Name);

    /// <summary>The option's value as the user types it and the CLI shows it; null for a flag.</summary>
    public string? ToShownValue() => Match<string?>(
        help => null,
        events => Grouped(events.Count),
        apiDuration => Duration.ToShownText(apiDuration.Duration),
        apiWorkers => Grouped(apiWorkers.Count),
        port => port.Number.ToString(CultureInfo.InvariantCulture),
        database => database.Name,
        resultsFolder => resultsFolder.Path,
        warmupEvents => Grouped(warmupEvents.Count),
        warmupApiCalls => Grouped(warmupApiCalls.Count),
        inactivityTimeout => Duration.ToShownText(inactivityTimeout.Duration),
        warmupInactivityTimeout => Duration.ToShownText(warmupInactivityTimeout.Duration),
        rabbitMqContainer => rabbitMqContainer.Container.ToShownText(),
        postgresContainer => postgresContainer.Container.ToShownText(),
        maxApiFailures => Grouped(maxApiFailures.Count),
        folder => folder.Path,
        unlisted => unlisted.Value);

    /// <summary>What the user types for this option.</summary>
    public IEnumerable<string> ToArguments()
    {
        return ToShownValue() is { } value ? [ToName(), RemoveThousandsSeparators(value)] : [ToName()];
    }

    private static RabbitMqContainer ReadRabbitMqContainer(string shown)
    {
        var container = Container.Read(shown);
        return new RabbitMqContainer(container);
    }

    private static PostgresContainer ReadPostgresContainer(string shown)
    {
        var container = Container.Read(shown);
        return new PostgresContainer(container);
    }

    /// <summary>
    /// The option named <paramref name="name"/> with the value shown as <paramref name="shown"/>, the reverse of
    /// <see cref="ToName"/> and <see cref="ToShownValue"/>: a value the option's case can't hold stays Unlisted.
    /// </summary>
    public static Option Read(string name, string? shown)
    {
        var value = shown is null ? null : RemoveThousandsSeparators(shown);
        Option? read = (name, value) switch
        {
            ("--help", null) => new Help(),
            ("--events", { } v) when int.TryParse(v, out var n) => new Events(n),
            ("--api-duration", { } v) when Duration.Read(v) is { } d => new ApiDuration(d),
            ("--api-workers", { } v) when int.TryParse(v, out var n) => new ApiWorkers(n),
            ("--port", { } v) when int.TryParse(v, out var n) => new Port(n),
            ("--database", { } v) => new Database(v),
            ("--results-folder", { } v) => new ResultsFolder(v),
            ("--warmup-events", { } v) when int.TryParse(v, out var n) => new WarmupEvents(n),
            ("--warmup-api-calls", { } v) when int.TryParse(v, out var n) => new WarmupApiCalls(n),
            ("--inactivity-timeout", { } v) when Duration.Read(v) is { } d => new InactivityTimeout(d),
            ("--warmup-inactivity-timeout", { } v) when Duration.Read(v) is { } d => new WarmupInactivityTimeout(d),
            ("--rabbitmq-container", { } v) => ReadRabbitMqContainer(v),
            ("--postgres-container", { } v) => ReadPostgresContainer(v),
            ("--max-api-failures", { } v) when int.TryParse(v, out var n) => new MaxApiFailures(n),
            ("--folder", { } v) => new Folder(v),
            _ => null
        };

        // A value the option's case can't hold stays as the CLI showed it, so a failing assertion names it.
        return read ?? new Unlisted(name, shown);
    }

    /// <summary>The row the configuration table shows this option's value in; null when it shows none.</summary>
    public string? ToConfigurationLabel() => Match<string?>(
        help => null,
        events => "Events",
        apiDuration => "API Duration",
        apiWorkers => "API Workers",
        port => "Port",
        database => "Database",
        resultsFolder => "Results Folder",
        warmupEvents => "Warmup Events",
        warmupApiCalls => "Warmup API Calls",
        inactivityTimeout => "Inactivity Timeout",
        warmupInactivityTimeout => null,
        rabbitMqContainer => null,
        postgresContainer => null,
        maxApiFailures => null,
        folder => null,
        unlisted => null);

    private static readonly Option[] s_configurationRows =
    [
        new Events(0), new ApiDuration(TimeSpan.Zero), new ApiWorkers(0), new Port(0), new Database(""),
        new ResultsFolder(""), new WarmupEvents(0), new WarmupApiCalls(0), new InactivityTimeout(TimeSpan.Zero)
    ];

    /// <summary>
    /// The option a configuration table row shows; derived from <see cref="ToConfigurationLabel"/> and
    /// <see cref="Read(string, string?)"/>.
    /// </summary>
    public static Option ReadConfigurationRow(string label, string shown)
    {
        if (s_configurationRows.FirstOrDefault(candidate => candidate.ToConfigurationLabel() == label) is { } row)
        {
            var name = row.ToName();
            return Read(name, shown);
        }

        return new Unlisted(label, shown);
    }

    private static string Grouped(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string RemoveThousandsSeparators(string shown) => shown.Replace(",", string.Empty, StringComparison.Ordinal);
}
