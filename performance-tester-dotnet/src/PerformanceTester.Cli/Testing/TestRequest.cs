using PerformanceTester.Cli.Configuration;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// A test run the user asked for, validated: where RabbitMQ and PostgreSQL are, and the run's settings.
/// </summary>
internal sealed record TestRequest(AppConfiguration Configuration, TestConfiguration Test);
