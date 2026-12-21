using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting;
using Xunit;

namespace PerformanceTester.Setup.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for Infrastructure integration tests.
/// Makes tests more readable by expressing assertions in domain language.
/// </summary>
public static class SetupAssertions
{
    /// <summary>
    /// Asserts that the current process is found listening on <paramref name="port"/>.
    /// </summary>
    public static async Task FindsCurrentProcessOnPort(
        this AssertingThat<ServiceDiscovery> assertingThat,
        Port port,
        TimeSpan timeout)
    {
        var found = await assertingThat.InstanceToAssert.FindProcessIdAsync(port, timeout);
        var processId = found.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to find the process, but: {failure.Error}"));
        Assert.Equal(Environment.ProcessId, processId.Value);
    }

    /// <summary>
    /// Asserts that the process <paramref name="expectedProcessId"/> is found listening on <paramref name="port"/>.
    /// </summary>
    public static async Task FindsProcessOnPort(
        this AssertingThat<ServiceDiscovery> assertingThat,
        Port port,
        int expectedProcessId,
        TimeSpan timeout)
    {
        var found = await assertingThat.InstanceToAssert.FindProcessIdAsync(port, timeout);
        var processId = found.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to find the process, but: {failure.Error}"));
        Assert.Equal(expectedProcessId, processId.Value);
    }

    /// <summary>
    /// Asserts that no process is found on <paramref name="port"/> within <paramref name="timeout"/>.
    /// </summary>
    public static async Task FindsNoProcessOnPort(
        this AssertingThat<ServiceDiscovery> assertingThat,
        Port port,
        TimeSpan timeout)
    {
        var found = await assertingThat.InstanceToAssert.FindProcessIdAsync(port, timeout);
        var failure = Assert.IsType<Result<ProcessId, string>.Failure>(found);
        Assert.Equal($"No service found on port {port} within {timeout}", failure.Error);
    }

    /// <summary>
    /// Asserts that clearing <paramref name="databaseName"/> succeeds.
    /// </summary>
    public static async Task Clears(this AssertingThat<DatabaseCleaner> assertingThat, DatabaseName databaseName)
    {
        var cleared = await assertingThat.InstanceToAssert.ClearAsync(databaseName);
        cleared.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to clear the database, but: {failure.Error.Describe()}"));
    }

    /// <summary>
    /// Asserts that clearing <paramref name="databaseName"/> fails because it doesn't exist.
    /// </summary>
    public static async Task FailsWithDatabaseNotFound(
        this AssertingThat<DatabaseCleaner> assertingThat,
        DatabaseName databaseName)
    {
        var cleared = await assertingThat.InstanceToAssert.ClearAsync(databaseName);
        var failure = Assert.IsType<Result<Unit, ClearDatabaseError>.Failure>(cleared);
        var error = Assert.IsType<ClearDatabaseError.DatabaseNotFound>(failure.Error);
        Assert.Equal(databaseName, error.Name);
    }

    /// <summary>
    /// Asserts that clearing any database fails because the server can't be reached (a value, not an exception).
    /// </summary>
    public static async Task FailsWithServerUnreachable(this AssertingThat<DatabaseCleaner> assertingThat)
    {
        var anyDatabase = DatabaseName.Parse("any_db").OrThrow();
        var cleared = await assertingThat.InstanceToAssert.ClearAsync(anyDatabase);
        var failure = Assert.IsType<Result<Unit, ClearDatabaseError>.Failure>(cleared);
        Assert.IsType<ClearDatabaseError.ServerUnreachable>(failure.Error);
    }

    /// <summary>
    /// Asserts that clearing every queue succeeds.
    /// </summary>
    public static async Task ClearsAllQueues(this AssertingThat<QueueCleaner> assertingThat)
    {
        var cleared = await assertingThat.InstanceToAssert.ClearAllAsync();
        cleared.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to clear the queues, but: {failure.Error}"));
    }

    /// <summary>
    /// Asserts that clearing the queues fails because they can't be listed (instead of reporting success, as it used
    /// to when the Management API was unreachable).
    /// </summary>
    public static async Task FailsToListQueues(this AssertingThat<QueueCleaner> assertingThat)
    {
        var cleared = await assertingThat.InstanceToAssert.ClearAllAsync();
        var failure = Assert.IsType<Result<Unit, string>.Failure>(cleared);
        Assert.StartsWith("Failed to list RabbitMQ queues", failure.Error);
    }

    /// <summary>
    /// Asserts that the specified database table has no rows.
    /// </summary>
    /// <param name="assertingThat">The AssertingThat wrapper around PostgreSQL</param>
    /// <param name="dbName">The name of the database to query</param>
    /// <param name="tableName">The name of the table to check</param>
    public static async Task DatabaseTableHasNoRows(
        this AssertingThat<PostgreSQL> assertingThat,
        string dbName,
        string tableName)
    {
        var rowCount = await assertingThat.InstanceToAssert.GetTotalRowCountAsync(dbName, tableName);
        Assert.Equal(0, rowCount);
    }

    /// <summary>
    /// Asserts that the specified database table has rows (count greater than zero).
    /// </summary>
    /// <param name="assertingThat">The AssertingThat wrapper around PostgreSQL</param>
    /// <param name="dbName">The name of the database to query</param>
    /// <param name="tableName">The name of the table to check</param>
    public static async Task DatabaseTableHasRows(
        this AssertingThat<PostgreSQL> assertingThat,
        string dbName,
        string tableName)
    {
        var rowCount = await assertingThat.InstanceToAssert.GetTotalRowCountAsync(dbName, tableName);
        Assert.True(rowCount > 0);
    }

    /// <summary>
    /// Asserts that the specified RabbitMQ queue has no messages.
    /// </summary>
    /// <param name="assertingThat">The AssertingThat wrapper around RabbitMQ</param>
    /// <param name="queueName">The name of the queue to check</param>
    public static async Task QueueHasNoMessages(
        this AssertingThat<IntegrationTesting.RabbitMQ> assertingThat,
        string queueName)
    {
        var messageCount = await assertingThat.InstanceToAssert.GetQueueMessageCountAsync(queueName);
        Assert.Equal(0u, messageCount);
    }

    /// <summary>
    /// Asserts that the specified RabbitMQ queue has the expected number of messages.
    /// </summary>
    /// <param name="assertingThat">The AssertingThat wrapper around RabbitMQ</param>
    /// <param name="queueName">The name of the queue to check</param>
    /// <param name="expectedCount">The expected number of messages</param>
    public static async Task QueueHasMessageCount(
        this AssertingThat<IntegrationTesting.RabbitMQ> assertingThat,
        string queueName,
        uint expectedCount)
    {
        var messageCount = await assertingThat.InstanceToAssert.GetQueueMessageCountAsync(queueName);
        Assert.Equal(expectedCount, messageCount);
    }

    /// <summary>
    /// Asserts that counting the rows of <paramref name="databaseName"/> finds <paramref name="expected"/>.
    /// </summary>
    public static async Task CountsRows(
        this AssertingThat<RowCounter> assertingThat,
        DatabaseName databaseName,
        int expected)
    {
        var counted = await assertingThat.InstanceToAssert.CountAsync(databaseName);
        var rows = counted.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to count the rows, but: {failure.Error}"));
        Assert.Equal(expected, rows.Value);
    }

    /// <summary>
    /// Asserts that counting the rows of <paramref name="databaseName"/> fails, naming the database.
    /// </summary>
    public static async Task FailsToCountRows(this AssertingThat<RowCounter> assertingThat, DatabaseName databaseName)
    {
        var counted = await assertingThat.InstanceToAssert.CountAsync(databaseName);
        var failure = Assert.IsType<Result<PerformanceTester.Setup.ValueObjects.RowCount, string>.Failure>(counted);
        Assert.StartsWith($"Failed to count the rows of '{databaseName}'", failure.Error);
    }
}
