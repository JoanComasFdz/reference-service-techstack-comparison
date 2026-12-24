using Npgsql;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.Tests.ValueObjects;

public sealed class PostgresConnectionStringTests
{
    private const string Server = "Host=localhost;Port=5432;Username=admin;Password=secret";

    public sealed class Parse
    {
        [Theory]
        [InlineData("", "PostgreSQL connection string cannot be empty")]
        [InlineData("   ", "PostgreSQL connection string cannot be empty")]
        [InlineData("Host=localhost;NoSuchKeyword=1", "PostgreSQL connection string is not in a format Npgsql accepts")]
        [InlineData("just some text", "PostgreSQL connection string is not in a format Npgsql accepts")]
        public void InvalidText_FailsWithoutQuotingIt(string value, string expectedError)
        {
            var parsed = PostgresConnectionString.Parse(value);
            var failure = Assert.IsType<Result<PostgresConnectionString, string>.Failure>(parsed);
            Assert.Equal(expectedError, failure.Error);
        }
    }

    public sealed class TargetDatabase
    {
        [Fact]
        public void OtherDatabase_KeepsTheServerAndSwitchesTheDatabase()
        {
            var connectionString = PostgresConnectionString.Parse(Server).OrThrow();
            var databaseName = DatabaseName.Parse("go_db").OrThrow();
            var forDatabase = connectionString.TargetDatabase(databaseName);
            Assert.Equal("Host=localhost;Port=5432;Username=admin;Password=secret;Database=go_db", forDatabase);
        }
    }

    public new sealed class ToString
    {
        [Fact]
        public void Password_IsMasked()
        {
            var connectionString = PostgresConnectionString.Parse(Server).OrThrow();
            var shown = $"{connectionString}";
            Assert.Equal("Host=localhost;Port=5432;Username=admin;Password=***", shown);
        }
    }

    public sealed class From
    {
        [Fact]
        public void SeparatorsInsideTheValues_AreKept()
        {
            const string password = "p;ss=word;Host=evil";
            var host = HostName.Parse("db").OrThrow();
            var port = Port.Parse(6543).OrThrow();
            var database = DatabaseName.Parse("metrics").OrThrow();
            var user = Username.Parse("admin").OrThrow();
            var secret = Password.Parse(password).OrThrow();

            var connectionString = PostgresConnectionString.From(host, port, database, user, secret);
            var parsed = new NpgsqlConnectionStringBuilder(connectionString.Value);
            Assert.Equal(password, parsed.Password);
            Assert.Equal("db", parsed.Host);
            Assert.Equal(6543, parsed.Port);
            Assert.Equal("metrics", parsed.Database);
        }
    }
}
