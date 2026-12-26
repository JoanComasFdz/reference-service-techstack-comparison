using Microsoft.Extensions.Logging;
using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Database;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Counts what a service stored: the rows of every table in its database's <c>public</c> schema, the tables
/// <see cref="DatabaseCleaner"/> empties. Each service stores one row per event and per write, so after a measured
/// phase that started from an empty database the count says whether the service did the work it answered for.
/// </summary>
public sealed partial class RowCounter
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Database {DatabaseName} holds {Rows} rows")]
    private partial void LogRowsCounted(DatabaseName databaseName, RowCount rows);

    private readonly PostgresConnectionString _connectionString;
    private readonly ILogger<RowCounter> _logger;

    internal RowCounter(PostgresConnectionString connectionString, ILogger<RowCounter> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Counts the rows of every table in <paramref name="databaseName"/>: zero when it has no table yet.
    /// </summary>
    /// <returns>The count; or a failure when the server can't be reached or the database doesn't exist.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<RowCount, string>> CountAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var databaseConnectionString = _connectionString.SwitchDatabase(databaseName);
            await using var connection = new NpgsqlConnection(databaseConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(CountStatement.AllTables, connection);
            var counted = await command.ExecuteScalarAsync(cancellationToken);
            return ToRowCount(databaseName, counted);
        }
        catch (NpgsqlException ex)
        {
            return new Result<RowCount, string>.Failure($"Failed to count the rows of '{databaseName}': {ex.Message}");
        }
    }

    private Result<RowCount, string> ToRowCount(DatabaseName databaseName, object? counted)
    {
        // The query always returns one non-negative bigint; a count past int's range is clamped, it can't match a run's.
        var rows = counted is long value ? Math.Min(value, int.MaxValue) : 0;
        var count = RowCount.Parse((int)rows).OrThrow();
        LogRowsCounted(databaseName, count);
        return new Result<RowCount, string>.Success(count);
    }
}
