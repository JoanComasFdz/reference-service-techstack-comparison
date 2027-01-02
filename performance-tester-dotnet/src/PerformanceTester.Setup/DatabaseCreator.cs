using Microsoft.Extensions.Logging;
using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Database;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Creates the database a launched service stores in, empty, when the PostgreSQL server doesn't have it yet. The
/// service creates its tables on startup.
/// </summary>
public sealed partial class DatabaseCreator
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Created database {DatabaseName}")]
    private partial void LogDatabaseCreated(DatabaseName databaseName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database {DatabaseName} already exists")]
    private partial void LogDatabaseExists(DatabaseName databaseName);

    // PostgreSQL's SQLSTATE for CREATE DATABASE of a name that exists.
    private const string DuplicateDatabase = "42P04";

    private readonly PostgresConnectionString _connectionString;
    private readonly ILogger<DatabaseCreator> _logger;

    internal DatabaseCreator(PostgresConnectionString connectionString, ILogger<DatabaseCreator> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Creates <paramref name="databaseName"/>, connected to the server's <c>postgres</c> database. One that exists is
    /// kept as it is: creating is tried, and PostgreSQL's answer that it exists is a success, so no check can go stale.
    /// </summary>
    /// <returns>A failure when the server can't be reached or refuses to create it.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> CreateIfMissingAsync(
        DatabaseName databaseName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var maintenance = _connectionString.SwitchDatabase(CreateStatement.MaintenanceDatabase);
            await using var connection = new NpgsqlConnection(maintenance);
            await connection.OpenAsync(cancellationToken);
            var statement = CreateStatement.Database(databaseName);
            await using var command = new NpgsqlCommand(statement, connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
            LogDatabaseCreated(databaseName);
            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (PostgresException ex) when (ex.SqlState == DuplicateDatabase)
        {
            LogDatabaseExists(databaseName);
            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (NpgsqlException ex)
        {
            return new Result<Unit, string>.Failure($"Failed to create the database '{databaseName}': {ex.Message}");
        }
    }
}
