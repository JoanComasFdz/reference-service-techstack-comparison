using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>How to build and start the service under test, and how to tell it is ready.</summary>
/// <param name="Port">The port it listens on.</param>
/// <param name="Database">The database it stores in, which the launch creates when it is missing.</param>
/// <param name="Build">The commands that build it, run in order before it starts (<c>go build</c>, <c>docker build</c>); none when it needs no build.</param>
/// <param name="Start">The command that runs it, until it is stopped.</param>
/// <param name="Environment">The environment variables the build steps and the service get, on top of the tester's own.</param>
/// <param name="ReadyLine">Text it prints once it is ready; none: ready once its port listens.</param>
/// <param name="StartTimeout">How long it has to print its ready line, and to listen on its port.</param>
public sealed record ServiceLaunch(
    Port Port,
    DatabaseName Database,
    IReadOnlyList<LaunchCommand> Build,
    LaunchCommand Start,
    IReadOnlyList<EnvironmentSetting> Environment,
    Option<ReadyLine> ReadyLine,
    StartTimeout StartTimeout);
