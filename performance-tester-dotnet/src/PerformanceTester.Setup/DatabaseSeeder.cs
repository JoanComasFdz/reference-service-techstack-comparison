using Microsoft.Extensions.Logging;
using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Loads a service's seed data: the SQL file its profile names, run in its database. The run seeds again after every
/// time it empties the database, so each measured phase starts from the same rows.
/// </summary>
public sealed partial class DatabaseSeeder
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded database {DatabaseName} from {SeedFile}")]
    private partial void LogDatabaseSeeded(DatabaseName databaseName, SeedFile seedFile);

    private readonly PostgresConnectionString _connectionString;
    private readonly ILogger<DatabaseSeeder> _logger;

    internal DatabaseSeeder(PostgresConnectionString connectionString, ILogger<DatabaseSeeder> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Reads <paramref name="seedFile"/> and runs it in <paramref name="databaseName"/>, in one transaction: all of it
    /// or nothing.
    /// </summary>
    /// <returns>
    /// A failure when the file can't be read, the server can't be reached, the database doesn't exist, or a statement
    /// fails.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> SeedAsync(
        DatabaseName databaseName,
        SeedFile seedFile,
        CancellationToken cancellationToken = default)
    {
        string sql;
        try
        {
            sql = await File.ReadAllTextAsync(seedFile.Value, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<Unit, string>.Failure($"Couldn't read the seed file {seedFile}: {ex.Message}");
        }

        try
        {
            var databaseConnectionString = _connectionString.SwitchDatabase(databaseName);
            await using var connection = new NpgsqlConnection(databaseConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            LogDatabaseSeeded(databaseName, seedFile);
            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (NpgsqlException ex)
        {
            return new Result<Unit, string>.Failure($"Failed to seed '{databaseName}' from {seedFile}: {ex.Message}");
        }
    }
}
