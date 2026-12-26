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
        var exists = await CheckDatabaseExistsAsync(databaseName, cancellationToken);
        return await exists.Match(
            success => success.Value
                ? TruncateWithRetryAsync(databaseName, cancellationToken)
                : FailNotFound(databaseName),
            failure => FailUnreachable(failure.Error));
    }

    private async Task<Result<bool, NpgsqlException>> CheckDatabaseExistsAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(_connectionString.Value);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection);
            command.Parameters.AddWithValue("@name", databaseName.Value);
            var found = await command.ExecuteScalarAsync(cancellationToken);
            return new Result<bool, NpgsqlException>.Success(found is not null);
        }
        catch (NpgsqlException ex)
        {
            return new Result<bool, NpgsqlException>.Failure(ex);
        }
    }

    private async Task<Result<Unit, ClearDatabaseError>> TruncateWithRetryAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken)
    {
        var truncated = await Retry.RunUntilSuccessAsync(
            (attempt, ct) => TruncateAllTablesAsync(databaseName, attempt, ct),
            MaxAttempts,
            RetryDelay,
            cancellationToken);
        return truncated.Match<Result<Unit, ClearDatabaseError>>(
            success => Succeed(databaseName),
            failure => FailAfterRetries(failure.Error));
    }

    private async Task<Result<Unit, NpgsqlException>> TruncateAllTablesAsync(
        DatabaseName databaseName,
        int attempt,
        CancellationToken cancellationToken)
    {
        try
        {
            var databaseConnectionString = _connectionString.SwitchDatabase(databaseName);
            await using var connection = new NpgsqlConnection(databaseConnectionString);
            await connection.OpenAsync(cancellationToken);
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

    private Task<Result<Unit, ClearDatabaseError>> FailNotFound(DatabaseName databaseName)
    {
        var notFound = new ClearDatabaseError.DatabaseNotFound(databaseName);
        return Fail(notFound);
    }

    private Task<Result<Unit, ClearDatabaseError>> FailUnreachable(NpgsqlException error)
    {
        var unreachable = new ClearDatabaseError.ServerUnreachable(error);
        return Fail(unreachable);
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
