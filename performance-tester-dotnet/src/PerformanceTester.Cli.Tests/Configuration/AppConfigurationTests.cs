using Npgsql;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Tests.Configuration;

public sealed class AppConfigurationTests
{
    [Fact]
    public void Parse_WhenNothingIsConfigured_ShouldTakeTheDockerComposeDefaults()
    {
        var values = new Dictionary<string, string>();

        var configuration = AppConfiguration.Parse(values).OrThrow();
        Assert.Equal("Host=localhost;Port=5432;Database=postgres;Username=admin;Password=admin", configuration.PostgresConnectionString.Value);
        Assert.Equal("amqp://admin:admin@localhost:5672", configuration.RabbitMqConnectionString.Value);
        Assert.Equal(15672, configuration.RabbitMqManagementPort.Value);
        Assert.Equal("performancetest-rabbitmq", configuration.RabbitMqContainerName.Value);
        Assert.Equal("performancetest-postgres", configuration.PostgresContainerName.Value);
    }

    [Fact]
    public void Parse_WhenValuesAreConfigured_ShouldBuildTheConnectionStringsFromThem()
    {
        var values = new Dictionary<string, string>
        {
            ["POSTGRES_HOST"] = "db",
            ["POSTGRES_PORT"] = "6543",
            ["POSTGRES_DB"] = "metrics",
            ["RABBITMQ_HOST"] = "broker",
            ["RABBITMQ_USER"] = "user@site",
            ["RABBITMQ_PASSWORD"] = "p:ss/word",
            ["RABBITMQ_VHOST"] = "test vhost",
            ["RABBITMQ_MANAGEMENT_PORT"] = "25672",
            ["RABBITMQ_CONTAINER"] = "my-rabbit",
        };

        var configuration = AppConfiguration.Parse(values).OrThrow();
        Assert.Equal("Host=db;Port=6543;Database=metrics;Username=admin;Password=admin", configuration.PostgresConnectionString.Value);
        Assert.Equal("amqp://user%40site:p%3Ass%2Fword@broker:5672/test%20vhost", configuration.RabbitMqConnectionString.Value);
        Assert.Equal(25672, configuration.RabbitMqManagementPort.Value);
        Assert.Equal("my-rabbit", configuration.RabbitMqContainerName.Value);
    }

    [Fact]
    public void Parse_WhenThePostgresPasswordHoldsSeparators_ShouldKeepThemInThePassword()
    {
        const string password = " p;ss=word;Host=evil ";
        var values = new Dictionary<string, string> { ["POSTGRES_PASSWORD"] = password };

        var configuration = AppConfiguration.Parse(values).OrThrow();
        var parsed = new NpgsqlConnectionStringBuilder(configuration.PostgresConnectionString.Value);
        Assert.Equal(password, parsed.Password);
        Assert.Equal("localhost", parsed.Host);
    }

    [Theory]
    [InlineData("evil@broker")]
    [InlineData("broker/vhost")]
    [InlineData("broker:1234")]
    public void Parse_WhenTheRabbitMqHostIsNotJustAHost_ShouldFail(string host)
    {
        var values = new Dictionary<string, string> { ["RABBITMQ_HOST"] = host };
        IReadOnlyList<string> expected = [$"RabbitMQ host '{host}' is not a valid host name or address"];

        var configuration = AppConfiguration.Parse(values);
        var errors = Results.ErrorOf(configuration);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenAPortIsNotANumber_ShouldFailWithTheReason()
    {
        var values = new Dictionary<string, string> { ["POSTGRES_PORT"] = "abc" };
        IReadOnlyList<string> expected = ["Port must be a number (got: 'abc')"];

        var configuration = AppConfiguration.Parse(values);
        var errors = Results.ErrorOf(configuration);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenAValueHasControlCharacters_ShouldShowItOnOneLine()
    {
        var values = new Dictionary<string, string> { ["RABBITMQ_PORT"] = "56\n72x" };
        IReadOnlyList<string> expected = ["Port must be a number (got: '56 72x')"];

        var configuration = AppConfiguration.Parse(values);
        var errors = Results.ErrorOf(configuration);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenAContainerNameIsEmpty_ShouldFail()
    {
        var values = new Dictionary<string, string> { ["RABBITMQ_CONTAINER"] = " " };
        IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty"];

        var configuration = AppConfiguration.Parse(values);
        var errors = Results.ErrorOf(configuration);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenSeveralValuesAreInvalid_ShouldFailWithEveryOne()
    {
        var values = new Dictionary<string, string>
        {
            ["POSTGRES_PORT"] = "abc",
            ["POSTGRES_HOST"] = " ",
            ["RABBITMQ_PORT"] = "0",
            ["POSTGRES_CONTAINER"] = "",
        };
        IReadOnlyList<string> expected =
        [
            "Host cannot be empty",
            "Port must be a number (got: 'abc')",
            "Port must be between 1 and 65535 (got: 0)",
            "PostgreSQL container name cannot be empty",
        ];

        var configuration = AppConfiguration.Parse(values);
        var errors = Results.ErrorOf(configuration);
        Assert.Equal(expected, errors);
    }
}
