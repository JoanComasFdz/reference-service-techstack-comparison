using PerformanceTester.Cli.Configuration;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Tests.Configuration;

public sealed class AppConfigurationTests
{
    public sealed class Parse
    {
        [Fact]
        public void NothingIsConfigured_TakesTheDockerComposeDefaults()
        {
            var values = new Dictionary<string, string>();

            var configuration = AppConfiguration.Parse(values).OrThrow();
            var postgres = configuration.Postgres;
            Assert.Equal("localhost", postgres.Host.Value);
            Assert.Equal(5432, postgres.Port.Value);
            Assert.Equal("postgres", postgres.Database.Value);
            Assert.Equal("admin", postgres.Username.Value);
            Assert.Equal("admin", postgres.Password.Value);
            Assert.Equal("amqp://admin:admin@localhost:5672", configuration.RabbitMqConnectionString.Value);
            Assert.Equal(15672, configuration.RabbitMqManagementPort.Value);
            Assert.Equal("performancetest-rabbitmq", configuration.Containers.RabbitMq);
            Assert.Equal("performancetest-postgres", configuration.Containers.Postgres);
        }

        [Fact]
        public void ValuesAreConfigured_TakesThem()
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
            var postgres = configuration.Postgres;
            Assert.Equal("db", postgres.Host.Value);
            Assert.Equal(6543, postgres.Port.Value);
            Assert.Equal("metrics", postgres.Database.Value);
            Assert.Equal("amqp://user%40site:p%3Ass%2Fword@broker:5672/test%20vhost", configuration.RabbitMqConnectionString.Value);
            Assert.Equal(25672, configuration.RabbitMqManagementPort.Value);
            Assert.Equal("my-rabbit", configuration.Containers.RabbitMq);
        }

        [Fact]
        public void ThePostgresPasswordHoldsSeparators_KeepsThemInThePassword()
        {
            const string password = " p;ss=word;Host=evil ";
            var values = new Dictionary<string, string> { ["POSTGRES_PASSWORD"] = password };

            var configuration = AppConfiguration.Parse(values).OrThrow();
            Assert.Equal(password, configuration.Postgres.Password.Value);
            Assert.Equal("localhost", configuration.Postgres.Host.Value);
        }

        [Theory]
        [InlineData("evil@broker")]
        [InlineData("broker/vhost")]
        [InlineData("broker:1234")]
        public void TheRabbitMqHostIsNotJustAHost_Fails(string host)
        {
            var values = new Dictionary<string, string> { ["RABBITMQ_HOST"] = host };
            IReadOnlyList<string> expected = [$"RabbitMQ host '{host}' is not a valid host name or address"];

            var configuration = AppConfiguration.Parse(values);
            var errors = Results.ReadError(configuration);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void APortIsNotANumber_FailsWithTheReason()
        {
            var values = new Dictionary<string, string> { ["POSTGRES_PORT"] = "abc" };
            IReadOnlyList<string> expected = ["Port must be a number (got: 'abc')"];

            var configuration = AppConfiguration.Parse(values);
            var errors = Results.ReadError(configuration);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AValueHasControlCharacters_ShowsItOnOneLine()
        {
            var values = new Dictionary<string, string> { ["RABBITMQ_PORT"] = "56\n72x" };
            IReadOnlyList<string> expected = ["Port must be a number (got: '56 72x')"];

            var configuration = AppConfiguration.Parse(values);
            var errors = Results.ReadError(configuration);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AContainerNameIsEmpty_Fails()
        {
            var values = new Dictionary<string, string> { ["RABBITMQ_CONTAINER"] = " " };
            IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty"];

            var configuration = AppConfiguration.Parse(values);
            var errors = Results.ReadError(configuration);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void SeveralValuesAreInvalid_FailsWithEveryOne()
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
            var errors = Results.ReadError(configuration);
            Assert.Equal(expected, errors);
        }
    }
}
