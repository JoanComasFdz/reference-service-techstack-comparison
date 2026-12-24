using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.Tests;

public sealed class ClearDatabaseErrorTests
{
    private static readonly NpgsqlException ConnectionRefused = new("Failed to connect to 127.0.0.1:1");

    public sealed class Describe
    {
        [Fact]
        public void SaysWhatWentWrongForEachError()
        {
            var goDb = DatabaseName.Parse("go_db").OrThrow();
            ClearDatabaseError unreachable = new ClearDatabaseError.ServerUnreachable(ConnectionRefused);
            ClearDatabaseError notFound = new ClearDatabaseError.DatabaseNotFound(goDb);
            ClearDatabaseError exhausted = new ClearDatabaseError.RetriesExhausted(2, ConnectionRefused);
            var descriptions = new[] { unreachable.Describe(), notFound.Describe(), exhausted.Describe() };
            string[] expected =
            [
                "PostgreSQL server unreachable: Failed to connect to 127.0.0.1:1",
                "Database 'go_db' not found",
                "All 2 attempts failed: Failed to connect to 127.0.0.1:1",
            ];
            Assert.Equal(expected, descriptions);
        }
    }
}
