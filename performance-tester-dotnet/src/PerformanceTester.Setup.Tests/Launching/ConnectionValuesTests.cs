using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Launching;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.Tests.Launching;

public sealed class ConnectionValuesTests
{
    private static readonly PostgresConnectionString Postgres = PostgresConnectionString.Parse("Host=localhost;Username=admin;Password=admin").OrThrow();

    private static readonly DatabaseName Database = DatabaseName.Parse("go_db").OrThrow();

    private static readonly Port ServicePort = Port.Parse(8094).OrThrow();

    public sealed class From
    {
        [Fact]
        public void ARabbitMqUriWithoutPortOrPath_HasTheDefaultPortAndVhost()
        {
            var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost").OrThrow();

            var values = ConnectionValues.From(Postgres, rabbitMq, Database, ServicePort);
            var port = values.Find("rabbitmq.port");
            Assert.Equal("5672", port);
            var vhost = values.Find("rabbitmq.vhost");
            Assert.Equal("/", vhost);
        }

        [Fact]
        public void AnAmqpsUriWithoutPort_HasTheTlsPort()
        {
            var rabbitMq = RabbitMqConnectionString.Parse("amqps://admin:admin@broker").OrThrow();

            var values = ConnectionValues.From(Postgres, rabbitMq, Database, ServicePort);
            var port = values.Find("rabbitmq.port");
            Assert.Equal("5671", port);
        }

        [Fact]
        public void APostgresConnectionStringWithoutPort_HasPostgresDefaultPort()
        {
            var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost").OrThrow();

            var values = ConnectionValues.From(Postgres, rabbitMq, Database, ServicePort);
            var port = values.Find("postgres.port");
            Assert.Equal("5432", port);
        }

        [Fact]
        public void TheRabbitMqUrl_IsTheTestersOwn()
        {
            var rabbitMq = RabbitMqConnectionString.Parse("amqp://admin:admin@localhost:5672/tests").OrThrow();

            var values = ConnectionValues.From(Postgres, rabbitMq, Database, ServicePort);
            var url = values.Find("rabbitmq.url");
            Assert.Equal("amqp://admin:admin@localhost:5672/tests", url);
        }
    }
}
