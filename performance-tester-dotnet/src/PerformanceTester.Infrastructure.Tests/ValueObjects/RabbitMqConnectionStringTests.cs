using PerformanceTester.EventPublishing.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.EventPublishing.Tests.ValueObjects;

public sealed class RabbitMqConnectionStringTests
{
    [Theory]
    [InlineData("amqp://admin:secret@localhost:5672")]
    [InlineData("amqps://admin:secret@rabbit.example.com:5671/vhost")]
    public void Parse_WhenAnAmqpUri_ShouldKeepTheWholeValue(string value)
    {
        var connectionString = RabbitMqConnectionString.Parse(value).OrThrow();
        Assert.Equal(value, connectionString.Value);
    }

    [Theory]
    [InlineData("", "RabbitMQ connection string cannot be empty")]
    [InlineData("   ", "RabbitMQ connection string cannot be empty")]
    [InlineData("localhost:5672", "RabbitMQ connection string must be an amqp:// or amqps:// URI")]
    [InlineData("/vhost", "RabbitMQ connection string must be an amqp:// or amqps:// URI")]
    [InlineData("http://admin:secret@localhost:15672", "RabbitMQ connection string must be an amqp:// or amqps:// URI")]
    public void Parse_WhenInvalid_ShouldFailWithTheReason(string value, string expectedError)
    {
        var parsed = RabbitMqConnectionString.Parse(value);
        var failure = Assert.IsType<Result<RabbitMqConnectionString, string>.Failure>(parsed);
        Assert.Equal(expectedError, failure.Error);
    }

    [Fact]
    public void ToString_ShouldMaskTheCredentials()
    {
        var connectionString = RabbitMqConnectionString.Parse("amqp://admin:secret@rabbit.local:5672/vhost").OrThrow();
        var shown = connectionString.ToString();
        Assert.Equal("amqp://***:***@rabbit.local:5672", shown);
    }

    [Fact]
    public void ToString_WithoutCredentials_ShouldShowSchemeHostAndPort()
    {
        var connectionString = RabbitMqConnectionString.Parse("amqp://rabbit.local:5673").OrThrow();
        var shown = connectionString.ToString();
        Assert.Equal("amqp://rabbit.local:5673", shown);
    }

    [Fact]
    public void ToString_WithoutAPort_ShouldLeaveThePortOut()
    {
        var connectionString = RabbitMqConnectionString.Parse("amqp://admin:secret@rabbit.local").OrThrow();
        var shown = connectionString.ToString();
        Assert.Equal("amqp://***:***@rabbit.local", shown);
    }

    [Fact]
    public void ToString_InInterpolation_ShouldNotLeakThePassword()
    {
        var connectionString = RabbitMqConnectionString.Parse("amqp://admin:secret@localhost:5672").OrThrow();
        var logged = $"Connecting to {connectionString}";
        Assert.DoesNotContain("secret", logged);
    }
}
