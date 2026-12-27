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
public sealed class DatabaseCleaner
{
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
    /// an error while truncating. Each attempt opens its own connection to the database.
    /// </summary>
    /// <returns>A failure when the server can't be reached, the database doesn't exist, or both attempts fail.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, ClearDatabaseError>> ClearAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken = default)
    {
        _logger.LogClearing(databaseName);
        var cleared = await Retry.RunUntilSuccessAsync(
            (attempt, ct) => ClearOnceAsync(databaseName, attempt, ct),
            IsRetried,
            LogRetry,
            MaxAttempts,
            RetryDelay,
            cancellationToken);
        return cleared.Tap(_ => _logger.LogCleared(databaseName));
    }

    /// <summary>Only a failed truncate is tried again: a missing database or server stays missing.</summary>
    private static bool IsRetried(ClearDatabaseError error) =>
        error.Match(
            serverUnreachable => false,
            databaseNotFound => false,
            retriesExhausted => true);

    /// <summary>
    /// The one attempt that is logged: one that will be tried again. The last one is the failure
    /// <see cref="ClearAsync"/> returns, which its caller logs.
    /// </summary>
    private void LogRetry(int attempt, ClearDatabaseError error)
    {
        var reason = error.DescribeCause();
        _logger.LogAttemptRetried(attempt, MaxAttempts, RetryDelay.TotalSeconds, reason);
    }

    private async Task<Result<Unit, ClearDatabaseError>> ClearOnceAsync(
        DatabaseName databaseName,
        int attempt,
        CancellationToken cancellationToken)
    {
        var connectionString = _connectionString.SwitchDatabase(databaseName);
        await using var connection = new NpgsqlConnection(connectionString);
        var opened = await OpenAsync(connection, databaseName, cancellationToken);
        return await opened.BindAsync(_ => TruncateAllTablesAsync(connection, attempt, cancellationToken));
    }

    /// <summary>
    /// Connects to <paramref name="databaseName"/> itself: PostgreSQL answers 3D000 when it doesn't exist.
    /// </summary>
    private static async Task<Result<Unit, ClearDatabaseError>> OpenAsync(
        NpgsqlConnection connection,
        DatabaseName databaseName,
        CancellationToken cancellationToken)
    {
        try
        {
            await connection.OpenAsync(cancellationToken);
            return new Result<Unit, ClearDatabaseError>.Success(Unit.Value);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            var notFound = new ClearDatabaseError.DatabaseNotFound(databaseName);
            return new Result<Unit, ClearDatabaseError>.Failure(notFound);
        }
        catch (NpgsqlException ex)
        {
            var unreachable = new ClearDatabaseError.ServerUnreachable(ex);
            return new Result<Unit, ClearDatabaseError>.Failure(unreachable);
        }
    }

    /// <summary>
    /// A failure is <see cref="ClearDatabaseError.RetriesExhausted"/> with the attempts so far: it is only returned
    /// when no attempt is left.
    /// </summary>
    private async Task<Result<Unit, ClearDatabaseError>> TruncateAllTablesAsync(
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
                    _logger.LogNoTables();
                    return Task.CompletedTask;
                });
            return new Result<Unit, ClearDatabaseError>.Success(Unit.Value);
        }
        catch (NpgsqlException ex)
        {
            var failed = new ClearDatabaseError.RetriesExhausted(attempt, ex);
            return new Result<Unit, ClearDatabaseError>.Failure(failed);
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
        _logger.LogExecuting(statement);
        await using var command = new NpgsqlCommand(statement, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogTruncated(tableCount);
    }
}
