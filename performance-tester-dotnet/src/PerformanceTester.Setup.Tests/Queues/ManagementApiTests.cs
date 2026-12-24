using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Queues;

namespace PerformanceTester.Setup.Tests.Queues;

public sealed class ManagementApiTests
{
    private static readonly Port StandardPort = Port.Parse(15672).OrThrow();

    [Fact]
    public void Parse_ShouldTakeHostCredentialsAndDefaultVhost()
    {
        var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
        var expectedUrl = new Uri("http://localhost:15672/api");
        var expected = new ManagementApi(expectedUrl, "admin", "secret", "/");
        Assert.Equal(expected, api);
    }

    [Fact]
    public void Parse_ShouldCallTheApiOnTheGivenPortWhateverTheAmqpPort()
    {
        var managementPort = Port.Parse(18080).OrThrow();
        var expected = new Uri("http://rabbit:18080/api");

        var connectionString = ParseAmqp("amqp://admin:secret@rabbit:20001");
        var api = ManagementApi.Parse(connectionString, managementPort).OrThrow();
        Assert.Equal(expected, api.BaseUrl);
    }

    [Fact]
    public void Parse_ShouldUnescapeCredentialsAndVhost()
    {
        // The CLI builds the string with Uri.EscapeDataString.
        var connectionString = ParseAmqp("amqp://perf%40team:p%40ss%3Aword@localhost:5672/test%2Fvhost");
        var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
        Assert.Equal("perf@team", api.User);
        Assert.Equal("p@ss:word", api.Password);
        Assert.Equal("test/vhost", api.Vhost);
    }

    [Theory]
    [InlineData("amqp://localhost:5672", "RabbitMQ connection string must include a user and a password (amqp://user:password@host)")]
    [InlineData("amqp://admin@localhost:5672", "RabbitMQ connection string must include a user and a password (amqp://user:password@host)")]
    public void Parse_WhenInvalid_ShouldFailWithTheReason(string connectionString, string expectedError)
    {
        var amqp = ParseAmqp(connectionString);
        var parsed = ManagementApi.Parse(amqp, StandardPort);
        var failure = Assert.IsType<Result<ManagementApi, string>.Failure>(parsed);
        Assert.Equal(expectedError, failure.Error);
    }

    [Fact]
    public void Urls_ShouldEscapeTheVhostAndTheQueueName()
    {
        var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
        var queues = api.BuildQueuesUrl();
        var purge = api.PurgeUrl("queue.with space");
        Assert.Equal("http://localhost:15672/api/queues/%2F", queues.AbsoluteUri);
        Assert.Equal("http://localhost:15672/api/queues/%2F/queue.with%20space/contents", purge.AbsoluteUri);
    }

    [Fact]
    public void BuildAuthorization_ShouldBeBasicWithTheCredentials()
    {
        var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
        var header = api.BuildAuthorization();
        Assert.Equal("Basic", header.Scheme);
        Assert.Equal("YWRtaW46c2VjcmV0", header.Parameter); // base64 of "admin:secret"
    }

    [Fact]
    public void ToString_ShouldNotShowThePassword()
    {
        var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
        var shown = $"{api}";
        Assert.DoesNotContain("secret", shown);
        Assert.Equal("http://localhost:15672/api (vhost '/', user 'admin')", shown);
    }

    private static RabbitMqConnectionString ParseAmqp(string value) => RabbitMqConnectionString.Parse(value).OrThrow();
}
