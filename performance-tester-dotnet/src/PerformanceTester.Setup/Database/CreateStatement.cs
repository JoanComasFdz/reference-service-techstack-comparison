using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.Database;

/// <summary>The statement that creates a database, and the database it runs in.</summary>
internal static class CreateStatement
{
    /// <summary>The database every PostgreSQL server has, to connect to when the service's doesn't exist yet.</summary>
    // A fixed, valid name.
    public static DatabaseName MaintenanceDatabase { get; } = DatabaseName.Parse("postgres").OrThrow();

    /// <summary>
    /// <c>CREATE DATABASE</c> for <paramref name="databaseName"/>, quoted as an identifier (a <c>"</c> in it doubled),
    /// so any name stays one name. A name can't be a parameter in PostgreSQL's DDL.
    /// </summary>
    public static string Database(DatabaseName databaseName)
    {
        var quoted = databaseName.Value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"CREATE DATABASE \"{quoted}\"";
    }
}
