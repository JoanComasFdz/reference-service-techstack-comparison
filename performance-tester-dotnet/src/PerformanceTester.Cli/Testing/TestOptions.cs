using PerformanceTester.Cli.Configuration;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The test command's options, parsed into a <see cref="TestRequest"/>. Pure.
/// </summary>
internal static class TestOptions
{
    private const string DatabaseRequired = "--database is required: the PostgreSQL database of the service under test (for example go_db)";

    /// <summary>
    /// The configuration and every option, each into its value object (the API's and the containers' through
    /// Orchestration, which parses them into the slices' own). The options don't depend on each other, so
    /// every one is checked, and the failure lists every reason: the configuration's first (each prefixed
    /// "Configuration error: "), then the options'. A container option that wasn't typed
    /// takes the configuration's container; a database that wasn't typed is a failure.
    /// </summary>
    public static Result<TestRequest, IReadOnlyList<string>> Parse(
        Result<AppConfiguration, IReadOnlyList<string>> configuration,
        TestOptionValues typed)
    {
        var app = configuration.MapError(PrefixConfigurationErrors);
        var service = ParseService(typed);
        var api = ApiSettings.Parse(typed.ApiDuration, typed.ApiWorkers, typed.MaxApiFailures);
        var warmup = ParseWarmup(typed);
        var containers = ContainerOverrides.Parse(typed.RabbitMqContainer, typed.PostgresContainer);
        var profile = ParseProfile(typed.Profile);
        var request = Validation.Combine(app, service, api, warmup, containers, profile, BuildRequest);
        return request.MapError(Validation.Flatten);
    }

    private static IReadOnlyList<string> PrefixConfigurationErrors(IReadOnlyList<string> reasons) =>
        reasons.Select(reason => $"Configuration error: {reason}").ToList();

    /// <summary>
    /// The profile the file names (each mistake prefixed "Profile error: "), or the reference service's when none was
    /// named.
    /// </summary>
    private static Result<ServiceProfile, IReadOnlyList<string>> ParseProfile(Option<Result<ProfileFile, string>> file) =>
        file.Match(
            some => ParseProfileText(some.Value),
            none => ReferenceProfile);

    private static Result<ServiceProfile, IReadOnlyList<string>> ReferenceProfile { get; } =
        new Result<ServiceProfile, IReadOnlyList<string>>.Success(ServiceProfile.Reference);

    private static Result<ServiceProfile, IReadOnlyList<string>> ParseProfileText(Result<ProfileFile, string> read)
    {
        var parsed = from file in read.MapError(ToReasons)
                     from profile in ServiceProfile.Parse(file.Text, file.Folder)
                     select profile;
        return parsed.MapError(PrefixProfileErrors);
    }

    private static IReadOnlyList<string> ToReasons(string reason) => [reason];

    private static IReadOnlyList<string> PrefixProfileErrors(IReadOnlyList<string> reasons) =>
        reasons.Select(ToProfileError).ToList();

    /// <summary>A mistake in the profile, on one line: YAML's messages, and values quoted from the file, may span several.</summary>
    private static string ToProfileError(string reason)
    {
        var cleaned = ControlCharacters.Clean(reason);
        return $"Profile error: {cleaned}";
    }

    /// <summary>The event test and the service under test: what is published, where, and how long to wait.</summary>
    private static Result<ServiceOptions, IReadOnlyList<string>> ParseService(TestOptionValues typed)
    {
        var events = EventCount.Parse(typed.Events);
        var port = Port.Parse(typed.Port);
        var database = typed.Database.Match(
            some => DatabaseName.Parse(some.Value),
            none => new Result<DatabaseName, string>.Failure(DatabaseRequired));
        var resultsFolder = ResultsOutputFolder.Parse(typed.ResultsFolder);
        var inactivityTimeout = InactivityTimeout.Parse(typed.InactivityTimeout);
        return Validation.Combine(
            events,
            port,
            database,
            resultsFolder,
            inactivityTimeout,
            (e, p, d, r, i) => new ServiceOptions(e, p, d, r, i));
    }

    private static Result<WarmupOptions, IReadOnlyList<string>> ParseWarmup(TestOptionValues typed)
    {
        var events = WarmupEventsCount.Parse(typed.WarmupEvents);
        var apiCalls = WarmupApiCallsCount.Parse(typed.WarmupApiCalls);
        var inactivityTimeout = InactivityTimeout.Parse(typed.WarmupInactivityTimeout);
        return Validation.Combine(events, apiCalls, inactivityTimeout, (e, a, i) => new WarmupOptions(e, a, i, typed.WarmupFixed));
    }

    private static TestRequest BuildRequest(
        AppConfiguration app,
        ServiceOptions service,
        ApiSettings api,
        WarmupOptions warmup,
        ContainerOverrides containers,
        ServiceProfile profile)
    {
        var monitored = app.Containers.With(containers);
        var warmupMode = warmup.Fixed ? WarmupMode.Fixed : WarmupMode.UntilSteady;
        var test = new TestConfiguration(
            service.Events,
            api,
            service.Port,
            warmup.Events,
            warmup.ApiCalls,
            service.Database,
            service.ResultsFolder,
            monitored,
            service.InactivityTimeout,
            warmup.InactivityTimeout,
            profile,
            warmupMode);
        return new TestRequest(app, test);
    }

    private sealed record ServiceOptions(
        EventCount Events,
        Port Port,
        DatabaseName Database,
        ResultsOutputFolder ResultsFolder,
        InactivityTimeout InactivityTimeout);

    private sealed record WarmupOptions(
        WarmupEventsCount Events,
        WarmupApiCallsCount ApiCalls,
        InactivityTimeout InactivityTimeout,
        bool Fixed);
}
