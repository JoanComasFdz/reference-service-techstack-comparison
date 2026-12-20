using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Queues;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.Queues;

public sealed class ManagementApiTests
{
    private static readonly Option<Port> NoPort = new Option<Port>.None();

    [Theory]
    [InlineData(5672, 15672)]
    [InlineData(20001, 20002)]
    [InlineData(29998, 29999)]
    [InlineData(30000, 15672)]
    [InlineData(5673, 15672)]
    [InlineData(-1, 15672)]   // no port in the connection string
    public void InferManagementPort_ShouldFollowTheKnownLayouts(int amqpPort, int expected)
    {
        var port = ManagementApi.InferManagementPort(amqpPort);
        Assert.Equal(expected, port);
    }

    [Fact]
    public void Parse_ShouldTakeHostCredentialsAndDefaultVhost()
    {
        var connectionString = Amqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, NoPort).OrThrow();
        var expectedUrl = new Uri("http://localhost:15672/api");
        var expected = new ManagementApi(expectedUrl, "admin", "secret", "/");
        Assert.Equal(expected, api);
    }

    [Fact]
    public void Parse_WithAGivenManagementPort_ShouldUseItInsteadOfInferring()
    {
        var given = Port.Parse(18080).OrThrow();
        var managementPort = new Option<Port>.Some(given);
        var expected = new Uri("http://rabbit:18080/api");

        var connectionString = Amqp("amqp://admin:secret@rabbit:5672");
        var api = ManagementApi.Parse(connectionString, managementPort).OrThrow();
        Assert.Equal(expected, api.BaseUrl);
    }

    [Fact]
    public void Parse_ShouldUnescapeCredentialsAndVhost()
    {
        // The CLI builds the string with Uri.EscapeDataString.
        var connectionString = Amqp("amqp://perf%40team:p%40ss%3Aword@localhost:5672/test%2Fvhost");
        var api = ManagementApi.Parse(connectionString, NoPort).OrThrow();
        Assert.Equal("perf@team", api.User);
        Assert.Equal("p@ss:word", api.Password);
        Assert.Equal("test/vhost", api.Vhost);
    }

    [Theory]
    [InlineData("amqp://localhost:5672", "RabbitMQ connection string must include a user and a password (amqp://user:password@host)")]
    [InlineData("amqp://admin@localhost:5672", "RabbitMQ connection string must include a user and a password (amqp://user:password@host)")]
    public void Parse_WhenInvalid_ShouldFailWithTheReason(string connectionString, string expectedError)
    {
        var amqp = Amqp(connectionString);
        var parsed = ManagementApi.Parse(amqp, NoPort);
        var failure = Assert.IsType<Result<ManagementApi, string>.Failure>(parsed);
        Assert.Equal(expectedError, failure.Error);
    }

    [Fact]
    public void Urls_ShouldEscapeTheVhostAndTheQueueName()
    {
        var connectionString = Amqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, NoPort).OrThrow();
        var queues = api.QueuesUrl();
        var purge = api.PurgeUrl("queue.with space");
        Assert.Equal("http://localhost:15672/api/queues/%2F", queues.AbsoluteUri);
        Assert.Equal("http://localhost:15672/api/queues/%2F/queue.with%20space/contents", purge.AbsoluteUri);
    }

    [Fact]
    public void Authorization_ShouldBeBasicWithTheCredentials()
    {
        var connectionString = Amqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, NoPort).OrThrow();
        var header = api.Authorization();
        Assert.Equal("Basic", header.Scheme);
        Assert.Equal("YWRtaW46c2VjcmV0", header.Parameter); // base64 of "admin:secret"
    }

    [Fact]
    public void ToString_ShouldNotShowThePassword()
    {
        var connectionString = Amqp("amqp://admin:secret@localhost:5672");
        var api = ManagementApi.Parse(connectionString, NoPort).OrThrow();
        var shown = $"{api}";
        Assert.DoesNotContain("secret", shown);
        Assert.Equal("http://localhost:15672/api (vhost '/', user 'admin')", shown);
    }

    private static RabbitMqConnectionString Amqp(string value) => RabbitMqConnectionString.Parse(value).OrThrow();
}
