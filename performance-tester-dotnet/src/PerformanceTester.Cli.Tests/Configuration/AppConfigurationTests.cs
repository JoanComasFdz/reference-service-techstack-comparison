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
        Assert.Equal("Host=localhost;Port=5432;Database=postgres;Username=admin;Password=admin", configuration.PostgresConnectionString);
        Assert.Equal("amqp://admin:admin@localhost:5672", configuration.RabbitMqConnectionString);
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
            ["RABBITMQ_CONTAINER"] = "my-rabbit",
        };

        var configuration = AppConfiguration.Parse(values).OrThrow();
        Assert.Equal("Host=db;Port=6543;Database=metrics;Username=admin;Password=admin", configuration.PostgresConnectionString);
        Assert.Equal("amqp://user%40site:p%3Ass%2Fword@broker:5672/test%20vhost", configuration.RabbitMqConnectionString);
        Assert.Equal("my-rabbit", configuration.RabbitMqContainerName.Value);
    }

    [Fact]
    public void Parse_WhenAPortIsNotANumber_ShouldFailWithTheReason()
    {
        var values = new Dictionary<string, string> { ["POSTGRES_PORT"] = "abc" };
        IReadOnlyList<string> expected = ["Port must be a number (got: 'abc')"];

        var configuration = AppConfiguration.Parse(values);
        Assert.Equal(expected, configuration.FailureError);
    }

    [Fact]
    public void Parse_WhenAValueHasControlCharacters_ShouldShowItOnOneLine()
    {
        var values = new Dictionary<string, string> { ["RABBITMQ_PORT"] = "56\n72x" };
        IReadOnlyList<string> expected = ["Port must be a number (got: '56 72x')"];

        var configuration = AppConfiguration.Parse(values);
        Assert.Equal(expected, configuration.FailureError);
    }

    [Fact]
    public void Parse_WhenAContainerNameIsEmpty_ShouldFail()
    {
        var values = new Dictionary<string, string> { ["RABBITMQ_CONTAINER"] = " " };
        IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty"];

        var configuration = AppConfiguration.Parse(values);
        Assert.Equal(expected, configuration.FailureError);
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
        Assert.Equal(expected, configuration.FailureError);
    }
}
