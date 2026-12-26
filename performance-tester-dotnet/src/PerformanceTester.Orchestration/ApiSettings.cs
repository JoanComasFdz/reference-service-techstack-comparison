using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// The API load tests' settings, read and write: how long each runs, with how many k6 workers, and after how many
/// failures in a row it stops. Parsed from plain values here, so a caller never needs the load tester's value objects.
/// </summary>
public sealed record ApiSettings
{
    internal ApiSettings(LoadDuration duration, VirtualUsers workers, ConsecutiveFailureLimit failureLimit)
    {
        LoadDuration = duration;
        VirtualUsers = workers;
        FailureLimit = failureLimit;
    }

    /// <summary>How long each API load test runs: at least 1 ms.</summary>
    public TimeSpan Duration => LoadDuration.Value;

    /// <summary>Concurrent API workers (k6 virtual users) in each API load test: 1 to 1,000.</summary>
    public int Workers => VirtualUsers.Value;

    /// <summary>Failures in a row after which a load test stops; 0 never stops it.</summary>
    public int MaxConsecutiveFailures => FailureLimit.Value;

    internal LoadDuration LoadDuration { get; }

    internal VirtualUsers VirtualUsers { get; }

    internal ConsecutiveFailureLimit FailureLimit { get; }

    /// <summary>
    /// Parses each value into its value object. They don't depend on each other, so every one is checked, and the
    /// failure lists every reason, in this order: the duration's, the workers', the failure limit's.
    /// </summary>
    /// <param name="duration">A duration as typed (<see cref="DurationText"/>) that k6 can run, so <c>0s</c> fails.</param>
    /// <param name="workers">Concurrent workers.</param>
    /// <param name="maxConsecutiveFailures">Failures in a row before a load test stops.</param>
    public static Result<ApiSettings, IReadOnlyList<string>> Parse(string duration, int workers, int maxConsecutiveFailures)
    {
        var loadDuration = ParseLoadDuration(duration);
        var virtualUsers = VirtualUsers.Parse(workers);
        var failureLimit = ConsecutiveFailureLimit.Parse(maxConsecutiveFailures);
        return Validation.Combine(loadDuration, virtualUsers, failureLimit, (d, w, f) => new ApiSettings(d, w, f));
    }

    private static Result<LoadDuration, string> ParseLoadDuration(string typed) =>
        from time in DurationText.Parse(typed, "API duration")
        from duration in LoadDuration.Parse(time).MapError(_ => $"Invalid API duration: '{typed}' is too short")
        select duration;
}
