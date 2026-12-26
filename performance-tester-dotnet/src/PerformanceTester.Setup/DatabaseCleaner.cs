using Microsoft.Extensions.Logging;
using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Database;
using PerformanceTester.Setup.Polling;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Empties a service's database between test runs: every table in the <c>public</c> schema, discovered at run time,
/// so no table names are hard-coded. The tables themselves are kept; the services create them on startup.
/// </summary>
public sealed partial class DatabaseCleaner
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Clearing database: {DatabaseName} ===")]
    private partial void LogClearing(DatabaseName databaseName);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No tables found (normal for an empty database)")]
    private partial void LogNoTables();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempt {Attempt}/{MaxAttempts} to clear the database failed")]
    private partial void LogAttemptFailed(Exception exception, int attempt, int maxAttempts);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Executing: {Statement}")]
    private partial void LogExecuting(string statement);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Truncated {TableCount} tables")]
    private partial void LogTruncated(int tableCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Database {DatabaseName} cleared successfully")]
    private partial void LogCleared(DatabaseName databaseName);

    private const int MaxAttempts = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private readonly PostgresConnectionString _connectionString;
    private readonly ILogger<DatabaseCleaner> _logger;

    internal DatabaseCleaner(PostgresConnectionString connectionString, ILogger<DatabaseCleaner> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Truncates every table of <paramref name="databaseName"/>, trying twice, 2 seconds apart, if PostgreSQL reports
    /// an error.
    /// </summary>
    /// <returns>A failure when the server can't be reached, the database doesn't exist, or both attempts fail.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, ClearDatabaseError>> ClearAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken = default)
    {
        LogClearing(databaseName);
        var opened = await OpenAsync(databaseName, cancellationToken);
        return await opened.Match(
            success => TruncateWithRetryAsync(success.Value, databaseName, cancellationToken),
            failure => Fail(failure.Error));
    }

    /// <summary>
    /// Connects to <paramref name="databaseName"/> itself: PostgreSQL answers 3D000 when it doesn't exist.
    /// </summary>
    private async Task<Result<NpgsqlConnection, ClearDatabaseError>> OpenAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken)
    {
        var connectionString = _connectionString.SwitchDatabase(databaseName);
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return new Result<NpgsqlConnection, ClearDatabaseError>.Success(connection);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            await connection.DisposeAsync();
            var notFound = new ClearDatabaseError.DatabaseNotFound(databaseName);
            return new Result<NpgsqlConnection, ClearDatabaseError>.Failure(notFound);
        }
        catch (NpgsqlException ex)
        {
            await connection.DisposeAsync();
            var unreachable = new ClearDatabaseError.ServerUnreachable(ex);
            return new Result<NpgsqlConnection, ClearDatabaseError>.Failure(unreachable);
        }
    }

    private async Task<Result<Unit, ClearDatabaseError>> TruncateWithRetryAsync(
        NpgsqlConnection connection,
        DatabaseName databaseName,
        CancellationToken cancellationToken)
    {
        await using (connection)
        {
            var truncated = await Retry.RunUntilSuccessAsync(
                (attempt, ct) => TruncateAllTablesAsync(connection, attempt, ct),
                MaxAttempts,
                RetryDelay,
                cancellationToken);
            return truncated.Match<Result<Unit, ClearDatabaseError>>(
                success => Succeed(databaseName),
                failure => FailAfterRetries(failure.Error));
        }
    }

    private async Task<Result<Unit, NpgsqlException>> TruncateAllTablesAsync(
        NpgsqlConnection connection,
        int attempt,
        CancellationToken cancellationToken)
    {
        try
        {
            var tables = await ListTablesAsync(connection, cancellationToken);
            var statement = TruncateStatement.Write(tables);
            await statement.Match(
                some => ExecuteAsync(connection, some.Value, tables.Count, cancellationToken),
                none =>
                {
                    LogNoTables();
                    return Task.CompletedTask;
                });
            return new Result<Unit, NpgsqlException>.Success(Unit.Value);
        }
        catch (NpgsqlException ex)
        {
            LogAttemptFailed(ex, attempt, MaxAttempts);
            return new Result<Unit, NpgsqlException>.Failure(ex);
        }
    }

    private static async Task<IReadOnlyList<string>> ListTablesAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        var tables = new List<string>();
        await using var command = new NpgsqlCommand(TruncateStatement.ListTables, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            tables.Add(name);
        }

        return tables;
    }

    private async Task ExecuteAsync(
        NpgsqlConnection connection,
        string statement,
        int tableCount,
        CancellationToken cancellationToken)
    {
        LogExecuting(statement);
        await using var command = new NpgsqlCommand(statement, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
        LogTruncated(tableCount);
    }

    private Result<Unit, ClearDatabaseError> Succeed(DatabaseName databaseName)
    {
        LogCleared(databaseName);
        return new Result<Unit, ClearDatabaseError>.Success(Unit.Value);
    }

    private Result<Unit, ClearDatabaseError> FailAfterRetries(NpgsqlException last)
    {
        var exhausted = new ClearDatabaseError.RetriesExhausted(MaxAttempts, last);
        return new Result<Unit, ClearDatabaseError>.Failure(exhausted);
    }

    private Task<Result<Unit, ClearDatabaseError>> Fail(ClearDatabaseError error)
    {
        var failure = new Result<Unit, ClearDatabaseError>.Failure(error);
        return Task.FromResult<Result<Unit, ClearDatabaseError>>(failure);
    }
}
