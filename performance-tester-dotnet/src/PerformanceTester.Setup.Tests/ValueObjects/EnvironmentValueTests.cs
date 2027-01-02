using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Launching;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.Tests.ValueObjects;

public sealed class EnvironmentValueTests
{
    private static ConnectionValues BuildValues()
    {
        var postgres = PostgresConnectionString.Parse("Host=db.local;Port=5433;Username=admin;Password=secret").OrThrow();
        var rabbitMq = RabbitMqConnectionString.Parse("amqp://guest:pa%40ss@broker.local:5673/tests").OrThrow();
        var database = DatabaseName.Parse("go_db").OrThrow();
        var port = Port.Parse(8094).OrThrow();
        return ConnectionValues.From(postgres, rabbitMq, database, port);
    }

    public sealed class Parse
    {
        [Fact]
        public void TextWithUnknownPlaceholders_FailsNamingEachOnceAndTheKnownOnes()
        {
            var parsed = EnvironmentValue.Parse("{{postgres.hots}}:{{db}}/{{db}}");

            var error = parsed.Match(success => "parsed", failure => failure.Error);
            Assert.StartsWith("Unknown placeholder {{postgres.hots}}, {{db}} (known: {{postgres.host}}, ", error);
        }

        [Fact]
        public void TextWithoutPlaceholders_IsKeptAsItIs()
        {
            var value = EnvironmentValue.Parse("50").OrThrow();

            var values = BuildValues();
            var rendered = value.Render(values);
            Assert.Equal("50", rendered);
        }
    }

    public sealed class Render
    {
        [Fact]
        public void EveryPlaceholder_IsReplacedByWhereTheTestersContainersAre()
        {
            var value = EnvironmentValue.Parse("{{postgres.host}} {{postgres.port}} {{postgres.user}} {{postgres.password}} {{postgres.database}} {{port}}").OrThrow();
            var values = BuildValues();

            var rendered = value.Render(values);
            Assert.Equal("db.local 5433 admin secret go_db 8094", rendered);
        }

        [Fact]
        public void RabbitMqPlaceholders_AreReadFromItsUriUnescaped()
        {
            var value = EnvironmentValue.Parse("{{ rabbitmq.host }} {{rabbitmq.port}} {{rabbitmq.user}} {{rabbitmq.password}} {{rabbitmq.vhost}}").OrThrow();
            var values = BuildValues();

            var rendered = value.Render(values);
            Assert.Equal("broker.local 5673 guest pa@ss tests", rendered);
        }

        [Fact]
        public void APostgresUrl_IsBuiltFromItsParts()
        {
            var value = EnvironmentValue.Parse("postgres://{{postgres.user}}:{{postgres.password}}@{{postgres.host}}:{{postgres.port}}/{{postgres.database}}").OrThrow();
            var values = BuildValues();

            var rendered = value.Render(values);
            Assert.Equal("postgres://admin:secret@db.local:5433/go_db", rendered);
        }
    }
}
