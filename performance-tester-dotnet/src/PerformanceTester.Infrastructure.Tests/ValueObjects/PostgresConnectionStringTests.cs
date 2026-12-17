using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ValueObjects;

public sealed class PostgresConnectionStringTests
{
    private const string Server = "Host=localhost;Port=5432;Username=admin;Password=secret";

    [Theory]
    [InlineData("", "PostgreSQL connection string cannot be empty")]
    [InlineData("   ", "PostgreSQL connection string cannot be empty")]
    [InlineData("Host=localhost;NoSuchKeyword=1", "PostgreSQL connection string is not in a format Npgsql accepts")]
    [InlineData("just some text", "PostgreSQL connection string is not in a format Npgsql accepts")]
    public void Parse_WhenInvalid_ShouldFailWithoutQuotingTheValue(string value, string expectedError)
    {
        var parsed = PostgresConnectionString.Parse(value);
        var failure = Assert.IsType<Result<PostgresConnectionString, string>.Failure>(parsed);
        Assert.Equal(expectedError, failure.Error);
    }

    [Fact]
    public void ForDatabase_ShouldKeepTheServerAndSwitchTheDatabase()
    {
        var connectionString = PostgresConnectionString.Parse(Server).OrThrow();
        var databaseName = DatabaseName.Create("go_db").OrThrow();
        var forDatabase = connectionString.ForDatabase(databaseName);
        Assert.Equal("Host=localhost;Port=5432;Username=admin;Password=secret;Database=go_db", forDatabase);
    }

    [Fact]
    public void ToString_ShouldMaskThePassword()
    {
        var connectionString = PostgresConnectionString.Parse(Server).OrThrow();
        var shown = $"{connectionString}";
        Assert.Equal("Host=localhost;Port=5432;Username=admin;Password=***", shown);
    }
}
