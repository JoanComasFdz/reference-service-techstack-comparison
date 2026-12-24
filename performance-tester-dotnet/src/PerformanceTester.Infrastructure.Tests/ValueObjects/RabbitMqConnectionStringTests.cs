using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ValueObjects;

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

    [Fact]
    public void From_ShouldEscapeTheCredentialsAndTheVhost()
    {
        var connectionString = ParseParts("user@site", "p:ss/word@x", "broker", "test vhost").OrThrow();
        Assert.Equal("amqp://user%40site:p%3Ass%2Fword%40x@broker:5672/test%20vhost", connectionString.Value);
    }

    [Fact]
    public void From_WithTheDefaultVhost_ShouldLeaveThePathOut()
    {
        var connectionString = ParseParts("admin", "admin", "localhost", "/").OrThrow();
        Assert.Equal("amqp://admin:admin@localhost:5672", connectionString.Value);
    }

    [Theory]
    [InlineData("evil@broker")]
    [InlineData("broker/path")]
    [InlineData("broker:1234")]
    [InlineData("bro ker")]
    public void From_WhenTheHostIsNotJustAHost_ShouldFail(string host)
    {
        var connectionString = ParseParts("admin", "admin", host, "/");
        var failure = Assert.IsType<Result<RabbitMqConnectionString, string>.Failure>(connectionString);
        Assert.Equal($"RabbitMQ host '{host}' is not a valid host name or address", failure.Error);
    }

    private static Result<RabbitMqConnectionString, string> ParseParts(string user, string password, string host, string vhost)
    {
        var username = Username.Parse(user).OrThrow();
        var secret = Password.Parse(password).OrThrow();
        var hostName = HostName.Parse(host).OrThrow();
        var port = Port.Parse(5672).OrThrow();
        return RabbitMqConnectionString.Parse(username, secret, hostName, port, vhost);
    }
}
