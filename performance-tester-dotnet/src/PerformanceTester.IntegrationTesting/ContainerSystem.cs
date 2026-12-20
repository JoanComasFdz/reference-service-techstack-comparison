using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting;

/// <summary>
/// A <see cref="System"/> that also reaches the test PostgreSQL and RabbitMQ containers.
/// Used with <see cref="ContainerIntegrationTestBase{TSystem}"/>, which starts the containers.
/// </summary>
public class ContainerSystem : System
{
    /// <summary>
    /// Represents the PostgreSQL database part of the system.
    /// </summary>
    public PostgreSQL PostgreSQL { get; private set; } = null!;

    /// <summary>
    /// Represents the RabbitMQ message broker part of the system.
    /// </summary>
    public RabbitMQ RabbitMQ { get; private set; } = null!;

    /// <summary>
    /// Initializes the system with connection details for PostgreSQL and RabbitMQ.
    /// </summary>
    /// <param name="postgresConnectionString">PostgreSQL connection string</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ AMQP connection string</param>
    /// <param name="rabbitMqManagementPort">Optional RabbitMQ Management API port</param>
    /// <param name="output">Optional test output helper for logging</param>
    internal Task InitializeAsync(string postgresConnectionString, string rabbitMqConnectionString, int? rabbitMqManagementPort = null, ITestOutputHelper? output = null)
    {
        PostgreSQL = new PostgreSQL(postgresConnectionString);
        RabbitMQ = new RabbitMQ(rabbitMqConnectionString, rabbitMqManagementPort);

        return InitializeAsync(output);
    }

    public override void Dispose()
    {
        base.Dispose();
        RabbitMQ?.Dispose();
    }
}
