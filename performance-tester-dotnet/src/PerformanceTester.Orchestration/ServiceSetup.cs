using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// How a run builds, starts and seeds the service itself. Where it listens and stores is the run's choice
/// (<c>--port</c>, <c>--database</c>), which the environment's placeholders pass on to it.
/// </summary>
/// <param name="Build">The commands that build it, in order; none when it needs no build.</param>
/// <param name="Start">The command that runs it, until the run stops it.</param>
/// <param name="Environment">The environment variables the build steps and the service get.</param>
/// <param name="ReadyLine">Text it prints once it is ready; none: ready once its port listens.</param>
/// <param name="StartTimeout">How long it has to be ready.</param>
/// <param name="Seed">The SQL file loaded into its database after every time the run empties it; none: it starts empty.</param>
public sealed record ServiceSetup(
    IReadOnlyList<LaunchCommand> Build,
    LaunchCommand Start,
    IReadOnlyList<EnvironmentSetting> Environment,
    Option<ReadyLine> ReadyLine,
    StartTimeout StartTimeout,
    Option<SeedFile> Seed)
{
    /// <summary>The launch of this service on <paramref name="port"/>, storing in <paramref name="database"/>.</summary>
    public ServiceLaunch ToLaunch(Port port, DatabaseName database) =>
        new(port, database, Build, Start, Environment, ReadyLine, StartTimeout);
}
