using Dunet;
using Npgsql;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Why <see cref="DatabaseCleaner.ClearAsync"/> couldn't empty a database.
/// </summary>
[Union]
public partial record ClearDatabaseError
{
    /// <summary>The PostgreSQL server couldn't be reached, or refused the connection.</summary>
    public partial record ServerUnreachable(NpgsqlException Error);

    /// <summary>The database doesn't exist on the server.</summary>
    public partial record DatabaseNotFound(DatabaseName Name);

    /// <summary>Emptying the tables failed on every attempt; <paramref name="Last"/> is the last error.</summary>
    public partial record RetriesExhausted(int Attempts, NpgsqlException Last);

    /// <summary>A sentence describing the error, for logs and for the test run's failure.</summary>
    public string Describe() =>
        Match(
            serverUnreachable => $"PostgreSQL server unreachable: {serverUnreachable.Error.Message}",
            databaseNotFound => $"Database '{databaseNotFound.Name}' not found",
            retriesExhausted => $"All {retriesExhausted.Attempts} attempts failed: {retriesExhausted.Last.Message}");

    /// <summary>What went wrong in the attempt itself, without how many attempts failed: PostgreSQL's message.</summary>
    public string DescribeCause() =>
        Match(
            serverUnreachable => serverUnreachable.Error.Message,
            databaseNotFound => $"Database '{databaseNotFound.Name}' not found",
            retriesExhausted => retriesExhausted.Last.Message);
}
