using System.Globalization;
using Dunet;
using PerformanceTester.Functional;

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
    /// An option exactly as typed or shown, with its value (<c>--events</c> / <c>-5</c>, or a configuration row the
    /// CLI shows in a form no case reads).
    /// </summary>
    public partial record Unlisted(string Name, string Value);

    /// <summary>An option without a value that no case names (<c>--bogus</c>).</summary>
    public partial record UnlistedFlag(string Name);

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
        unlisted => unlisted.Name,
        unlistedFlag => unlistedFlag.Name);

    /// <summary>The option's value as the user types it and the CLI shows it; none for a flag.</summary>
    public PerformanceTester.Functional.Option<string> ToShownValue() => Match(
        help => ShowNothing(),
        events => ShowCount(events.Count),
        apiDuration => ShowDuration(apiDuration.Duration),
        apiWorkers => ShowCount(apiWorkers.Count),
        port => ShowNumber(port.Number),
        database => Show(database.Name),
        resultsFolder => Show(resultsFolder.Path),
        warmupEvents => ShowCount(warmupEvents.Count),
        warmupApiCalls => ShowCount(warmupApiCalls.Count),
        inactivityTimeout => ShowDuration(inactivityTimeout.Duration),
        warmupInactivityTimeout => ShowDuration(warmupInactivityTimeout.Duration),
        rabbitMqContainer => ShowContainer(rabbitMqContainer.Container),
        postgresContainer => ShowContainer(postgresContainer.Container),
        maxApiFailures => ShowCount(maxApiFailures.Count),
        folder => Show(folder.Path),
        unlisted => Show(unlisted.Value),
        unlistedFlag => ShowNothing());

    /// <summary>What the user types for this option.</summary>
    public IEnumerable<string> ToArguments()
    {
        var name = ToName();
        var value = ToShownValue();
        return value.Match<IEnumerable<string>>(
            some => [name, RemoveThousandsSeparators(some.Value)],
            none => [name]);
    }

    /// <summary>
    /// The option named <paramref name="name"/> with the value shown as <paramref name="shown"/> (none for a flag), the
    /// reverse of <see cref="ToName"/> and <see cref="ToShownValue"/>: a value the option's case can't hold stays
    /// Unlisted, as the CLI showed it, so a failing assertion names it.
    /// </summary>
    public static Option Read(string name, PerformanceTester.Functional.Option<string> shown) =>
        shown.Match(
            some => ReadValued(name, some.Value),
            none => ReadFlag(name));

    /// <summary>The option a configuration table row shows; the reverse of <see cref="ToConfigurationLabel"/>.</summary>
    public static Option ReadConfigurationRow(string label, string shown)
    {
        var unlisted = new Unlisted(label, shown);
        return s_configurationRows
            .Where(candidate => IsShownIn(candidate, label))
            .Select(row => ReadValued(row.ToName(), shown))
            .DefaultIfEmpty(unlisted)
            .First();
    }

    /// <summary>The row the configuration table shows this option's value in; none when it shows none.</summary>
    public PerformanceTester.Functional.Option<string> ToConfigurationLabel() => Match(
        help => ShowNothing(),
        events => Show("Events"),
        apiDuration => Show("API Duration"),
        apiWorkers => Show("API Workers"),
        port => Show("Port"),
        database => Show("Database"),
        resultsFolder => Show("Results Folder"),
        warmupEvents => Show("Warmup Events"),
        warmupApiCalls => Show("Warmup API Calls"),
        inactivityTimeout => Show("Inactivity Timeout"),
        warmupInactivityTimeout => ShowNothing(),
        rabbitMqContainer => ShowNothing(),
        postgresContainer => ShowNothing(),
        maxApiFailures => ShowNothing(),
        folder => ShowNothing(),
        unlisted => ShowNothing(),
        unlistedFlag => ShowNothing());

    private static readonly Option[] s_configurationRows =
    [
        new Events(0), new ApiDuration(TimeSpan.Zero), new ApiWorkers(0), new Port(0), new Database(""),
        new ResultsFolder(""), new WarmupEvents(0), new WarmupApiCalls(0), new InactivityTimeout(TimeSpan.Zero)
    ];

    private static bool IsShownIn(Option option, string label)
    {
        var row = option.ToConfigurationLabel();
        return row.Match(some => some.Value == label, none => false);
    }

    private static Option ReadFlag(string name) => name switch
    {
        "--help" => new Help(),
        _ => new UnlistedFlag(name)
    };

    private static Option ReadValued(string name, string shown)
    {
        var value = RemoveThousandsSeparators(shown);
        var unlisted = new Unlisted(name, shown);
        return name switch
        {
            "--events" => ReadCount(value, unlisted, n => new Events(n)),
            "--api-duration" => ReadDuration(value, unlisted, d => new ApiDuration(d)),
            "--api-workers" => ReadCount(value, unlisted, n => new ApiWorkers(n)),
            "--port" => ReadCount(value, unlisted, n => new Port(n)),
            "--database" => new Database(value),
            "--results-folder" => new ResultsFolder(value),
            "--warmup-events" => ReadCount(value, unlisted, n => new WarmupEvents(n)),
            "--warmup-api-calls" => ReadCount(value, unlisted, n => new WarmupApiCalls(n)),
            "--inactivity-timeout" => ReadDuration(value, unlisted, d => new InactivityTimeout(d)),
            "--warmup-inactivity-timeout" => ReadDuration(value, unlisted, d => new WarmupInactivityTimeout(d)),
            "--rabbitmq-container" => ReadRabbitMqContainer(value),
            "--postgres-container" => ReadPostgresContainer(value),
            "--max-api-failures" => ReadCount(value, unlisted, n => new MaxApiFailures(n)),
            "--folder" => new Folder(value),
            _ => unlisted
        };
    }

    private static Option ReadCount(string value, Unlisted unlisted, Func<int, Option> toOption)
    {
        return int.TryParse(value, out var count) ? toOption(count) : unlisted;
    }

    private static Option ReadDuration(string value, Unlisted unlisted, Func<TimeSpan, Option> toOption)
    {
        var duration = Duration.Read(value);
        return duration.Match(some => toOption(some.Value), none => unlisted);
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

    private static PerformanceTester.Functional.Option<string> ShowCount(int value)
    {
        var grouped = value.ToString("N0", CultureInfo.InvariantCulture);
        return Show(grouped);
    }

    private static PerformanceTester.Functional.Option<string> ShowNumber(int value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        return Show(text);
    }

    private static PerformanceTester.Functional.Option<string> ShowDuration(TimeSpan duration)
    {
        var text = Duration.ToShownText(duration);
        return Show(text);
    }

    private static PerformanceTester.Functional.Option<string> ShowContainer(Container container)
    {
        var text = container.ToShownText();
        return Show(text);
    }

    private static PerformanceTester.Functional.Option<string> Show(string value) => new PerformanceTester.Functional.Option<string>.Some(value);

    private static PerformanceTester.Functional.Option<string> ShowNothing() => new PerformanceTester.Functional.Option<string>.None();

    private static string RemoveThousandsSeparators(string shown) => shown.Replace(",", string.Empty, StringComparison.Ordinal);
}
