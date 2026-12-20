using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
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
    /// The configuration and every option, each into its value object. The options don't depend on each other, so
    /// every one is checked, and the failure lists every reason: the configuration's first (each prefixed
    /// "Configuration error: "), then the options'. A container option that wasn't typed
    /// takes the configuration's container; a database that wasn't typed is a failure.
    /// </summary>
    public static Result<TestRequest, IReadOnlyList<string>> Parse(
        Result<AppConfiguration, IReadOnlyList<string>> configuration,
        TestOptionValues typed)
    {
        var app = configuration.MapError(ConfigurationErrors);
        var service = Service(typed);
        var api = Api(typed);
        var warmup = Warmup(typed);
        var containers = Containers(typed);
        var request = Validation.Combine(app, service, api, warmup, containers, Request);
        return request.MapError(Validation.Flatten);
    }

    private static IReadOnlyList<string> ConfigurationErrors(IReadOnlyList<string> reasons) =>
        reasons.Select(reason => $"Configuration error: {reason}").ToList();

    /// <summary>The event test and the service under test: what is published, where, and how long to wait.</summary>
    private static Result<ServiceOptions, IReadOnlyList<string>> Service(TestOptionValues typed)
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

    /// <summary>The API load tests, read and write: parsed into the load tester's own value objects.</summary>
    private static Result<ApiOptions, IReadOnlyList<string>> Api(TestOptionValues typed)
    {
        var duration = ApiDuration(typed.ApiDuration);
        var workers = VirtualUsers.Parse(typed.ApiWorkers);
        var failureLimit = ConsecutiveFailureLimit.Parse(typed.MaxApiFailures);
        return Validation.Combine(duration, workers, failureLimit, (d, w, f) => new ApiOptions(d, w, f));
    }

    /// <summary>
    /// <c>--api-duration</c>: a duration as typed (<see cref="DurationText"/>) that k6 can run, so <c>0s</c> fails
    /// here, before anything runs.
    /// </summary>
    private static Result<LoadDuration, string> ApiDuration(string typed) =>
        from time in DurationText.Parse(typed, "API duration")
        from duration in LoadDuration.Parse(time).MapError(_ => $"Invalid API duration: '{typed}' is too short")
        select duration;

    private static Result<WarmupOptions, IReadOnlyList<string>> Warmup(TestOptionValues typed)
    {
        var events = WarmupEventsCount.Parse(typed.WarmupEvents);
        var apiCalls = WarmupApiCallsCount.Parse(typed.WarmupApiCalls);
        var inactivityTimeout = InactivityTimeout.Parse(typed.WarmupInactivityTimeout);
        return Validation.Combine(events, apiCalls, inactivityTimeout, (e, a, i) => new WarmupOptions(e, a, i, typed.WarmupFixed));
    }

    /// <summary>The containers the options name; none where an option wasn't typed.</summary>
    private static Result<ContainerOptions, IReadOnlyList<string>> Containers(TestOptionValues typed)
    {
        var rabbitMq = Typed(typed.RabbitMqContainer, RabbitMqContainerName.Parse);
        var postgres = Typed(typed.PostgresContainer, PostgresContainerName.Parse);
        return Validation.Combine(rabbitMq, postgres, (r, p) => new ContainerOptions(r, p));
    }

    /// <summary>The value <paramref name="parse"/> makes of the typed text, or none when nothing was typed.</summary>
    private static Result<Option<T>, string> Typed<T>(Option<string> typed, Func<string, Result<T, string>> parse)
    {
        Option<T> notTyped = new Option<T>.None();
        return typed.Match(
            some => parse(some.Value).Select(value => (Option<T>)new Option<T>.Some(value)),
            none => new Result<Option<T>, string>.Success(notTyped));
    }

    private static TestRequest Request(
        AppConfiguration app,
        ServiceOptions service,
        ApiOptions api,
        WarmupOptions warmup,
        ContainerOptions containers)
    {
        var rabbitMqContainer = containers.RabbitMq.Match(some => some.Value, none => app.RabbitMqContainerName);
        var postgresContainer = containers.Postgres.Match(some => some.Value, none => app.PostgresContainerName);
        var warmupMode = warmup.Fixed ? WarmupMode.Fixed : WarmupMode.UntilSteady;
        var test = new TestConfiguration(
            service.Events,
            api.Duration,
            api.Workers,
            service.Port,
            warmup.Events,
            warmup.ApiCalls,
            service.Database,
            service.ResultsFolder,
            rabbitMqContainer,
            postgresContainer,
            service.InactivityTimeout,
            warmup.InactivityTimeout,
            api.FailureLimit,
            warmupMode);
        return new TestRequest(app, test);
    }

    private sealed record ServiceOptions(
        EventCount Events,
        Port Port,
        DatabaseName Database,
        ResultsOutputFolder ResultsFolder,
        InactivityTimeout InactivityTimeout);

    private sealed record ApiOptions(LoadDuration Duration, VirtualUsers Workers, ConsecutiveFailureLimit FailureLimit);

    private sealed record WarmupOptions(
        WarmupEventsCount Events,
        WarmupApiCallsCount ApiCalls,
        InactivityTimeout InactivityTimeout,
        bool Fixed);

    private sealed record ContainerOptions(Option<RabbitMqContainerName> RabbitMq, Option<PostgresContainerName> Postgres);
}
