using System.Data;
using System.Text;
using JoanComasFdz.AssertingThat;
using Npgsql;
using RabbitMQ.Client;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting.Tests.Infrastructure;

/// <summary>
/// Assertions on the containers <see cref="ContainerManager"/> starts and the helpers a <see cref="ContainerSystem"/> exposes
/// for them.
/// </summary>
internal static class ContainerAssertions
{
    /// <summary>
    /// Asserts that the system's connection strings to PostgreSQL and RabbitMQ are filled in: the containers started.
    /// </summary>
    public static AssertingThat<ContainerSystem> HasStartedTheContainers(
        this AssertingThat<ContainerSystem> assertingThat)
    {
        var system = assertingThat.InstanceToAssert;
        Assert.NotEmpty(system.PostgreSQL.ConnectionString);
        Assert.NotEmpty(system.RabbitMQ.ConnectionString);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that a connection to PostgreSQL opens right away and answers <c>SELECT 1</c>.
    /// </summary>
    public static async Task AnswersQueries(
        this AssertingThat<PostgreSQL> assertingThat)
    {
        await using var connection = new NpgsqlConnection(assertingThat.InstanceToAssert.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        var result = await command.ExecuteScalarAsync();
        Assert.Equal(ConnectionState.Open, connection.State);
        Assert.Equal(1, result);
    }

    /// <summary>
    /// Asserts that a connection to RabbitMQ opens right away.
    /// </summary>
    public static async Task AcceptsConnections(
        this AssertingThat<RabbitMQ> assertingThat)
    {
        var factory = CreateFactory(assertingThat);
        await using var connection = await factory.CreateConnectionAsync();
        Assert.True(connection.IsOpen);
    }

    /// <summary>
    /// Asserts that a message published to a new, exclusive <paramref name="queueName"/> can be read back from it.
    /// </summary>
    public static async Task RoundTripsAMessageThrough(
        this AssertingThat<RabbitMQ> assertingThat,
        string queueName)
    {
        const string message = "test-message";

        var factory = CreateFactory(assertingThat);
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(queue: queueName, durable: false, exclusive: true, autoDelete: true, arguments: null);
        var body = Encoding.UTF8.GetBytes(message);
        await channel.BasicPublishAsync(exchange: "", routingKey: queueName, body: body);
        var result = await channel.BasicGetAsync(queueName, autoAck: true);
        Assert.True(connection.IsOpen);
        Assert.NotNull(result);
        var receivedBytes = result.Body.ToArray();
        var received = Encoding.UTF8.GetString(receivedBytes);
        Assert.Equal(message, received);
    }

    /// <summary>
    /// Asserts that every access to <see cref="ContainerManager.Instance"/> returns the same manager.
    /// </summary>
    public static AssertingThat<ContainerManager> IsTheOnlyInstance(
        this AssertingThat<ContainerManager> assertingThat)
    {
        var again = ContainerManager.Instance;
        Assert.Same(assertingThat.InstanceToAssert, again);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that starting the containers three times in a row doesn't throw and keeps the same connection strings:
    /// the containers are reused, not restarted.
    /// </summary>
    public static async Task StartsIdempotently(
        this AssertingThat<ContainerManager> assertingThat,
        ITestOutputHelper output)
    {
        var manager = assertingThat.InstanceToAssert;
        await manager.EnsureStartedAsync(output);
        var postgres = manager.PostgresConnectionString;
        var rabbitMq = manager.RabbitMqConnectionString;

        var exception = await Record.ExceptionAsync(async () =>
        {
            await manager.EnsureStartedAsync(output);
            await manager.EnsureStartedAsync(output);
        });

        Assert.Null(exception);
        Assert.NotEmpty(manager.PostgresConnectionString);
        Assert.NotEmpty(manager.RabbitMqConnectionString);
        Assert.Equal(postgres, manager.PostgresConnectionString);
        Assert.Equal(rabbitMq, manager.RabbitMqConnectionString);
    }

    private static ConnectionFactory CreateFactory(AssertingThat<RabbitMQ> assertingThat)
    {
        var brokerUri = new Uri(assertingThat.InstanceToAssert.ConnectionString);
        return new ConnectionFactory { Uri = brokerUri };
    }
}
