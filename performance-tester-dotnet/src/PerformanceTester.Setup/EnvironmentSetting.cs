using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>An environment variable the build steps and the service are started with.</summary>
/// <param name="Name">The variable.</param>
/// <param name="Value">Its value, with placeholders for where the tester's PostgreSQL and RabbitMQ are.</param>
public sealed record EnvironmentSetting(EnvironmentVariableName Name, EnvironmentValue Value);
