using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Profiles;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// What the run sends to the service under test and what it waits for: the events it publishes, the events the service
/// publishes back for each one, and the two APIs it calls. Without a profile of their own, runs use
/// <see cref="Reference"/>, the reference service's.
/// </summary>
/// <param name="Exchange">The exchange both kinds of events go through.</param>
/// <param name="Published">The event the run publishes, with its body template.</param>
/// <param name="Replies">The routing key of the events the service publishes back, one per event it processed.</param>
/// <param name="Read">The API the read test calls.</param>
/// <param name="Write">The API the write test calls.</param>
/// <param name="Service">How the run builds, starts and seeds the service itself; none: it is running already.</param>
public sealed record ServiceProfile(
    ExchangeName Exchange,
    EventMessage Published,
    RoutingKey Replies,
    ApiEndpoint Read,
    ApiEndpoint Write,
    Option<ServiceSetup> Service)
{
    /// <summary>
    /// The reference service's profile, the one every implementation in <c>implementations/</c> follows:
    /// <c>Profiles/reference-service.yaml</c>, built into the tester.
    /// </summary>
    public static ServiceProfile Reference { get; } = ReferenceProfile.Load();

    /// <summary>
    /// Parses a profile from its YAML text (JSON is YAML too). Fails, listing every mistake with where it is
    /// (<c>events.publish.body</c>), when the text isn't one YAML document, a field is missing, unknown or of the wrong kind, or a value is invalid. Relative
    /// folders and files in its <c>service</c> section are relative to <paramref name="folder"/>, the profile's own.
    /// </summary>
    public static Result<ServiceProfile, IReadOnlyList<string>> Parse(string yaml, string folder) =>
        from profileFolder in ParseFolder(folder)
        from profile in ProfileSections.Parse(yaml, profileFolder)
        select profile;

    private static Result<WorkingFolder, IReadOnlyList<string>> ParseFolder(string folder) =>
        WorkingFolder.Parse(folder).MapError(error => (IReadOnlyList<string>)[$"The profile's folder: {error}"]);

    /// <summary>The events the consumer counts.</summary>
    public ServiceEvents ToServiceEvents() => new(Exchange, Replies);
}
