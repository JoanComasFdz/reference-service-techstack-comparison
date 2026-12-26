using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Queues;

namespace PerformanceTester.Setup.Tests.Queues;

public sealed class ManagementApiTests
{
    private static readonly Port StandardPort = Port.Parse(15672).OrThrow();

    private static RabbitMqConnectionString ParseAmqp(string value) => RabbitMqConnectionString.Parse(value).OrThrow();

    public sealed class BuildQueuesUrl
    {
        [Fact]
        public void TheDefaultVhost_IsEscaped()
        {
            var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
            var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();

            var queues = api.BuildQueuesUrl();
            Assert.Equal("http://localhost:15672/api/queues/%2F", queues.AbsoluteUri);
        }
    }

    public sealed class BuildPurgeUrl
    {
        [Fact]
        public void TheVhostAndTheQueueName_AreEscaped()
        {
            var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
            var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();

            var purge = api.BuildPurgeUrl("queue.with space");
            Assert.Equal("http://localhost:15672/api/queues/%2F/queue.with%20space/contents", purge.AbsoluteUri);
        }
    }

    public sealed class Parse
    {
        [Fact]
        public void UrlWithoutAVhost_TakesTheHostTheCredentialsAndTheDefaultVhost()
        {
            var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
            var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
            var expectedUrl = new Uri("http://localhost:15672/api");
            Assert.Equal(expectedUrl, api.BaseUrl);
            Assert.Equal("admin", api.User);
            Assert.Equal("secret", api.Password);
            Assert.Equal("/", api.Vhost);
        }

        [Fact]
        public void AnyAmqpPort_CallsTheApiOnTheManagementPort()
        {
            var managementPort = Port.Parse(18080).OrThrow();
            var expected = new Uri("http://rabbit:18080/api");

            var connectionString = ParseAmqp("amqp://admin:secret@rabbit:20001");
            var api = ManagementApi.Parse(connectionString, managementPort).OrThrow();
            Assert.Equal(expected, api.BaseUrl);
        }

        [Fact]
        public void EscapedUrl_UnescapesTheCredentialsAndTheVhost()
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
        public void NoUserOrPassword_FailsWithTheReason(string connectionString, string expectedError)
        {
            var amqp = ParseAmqp(connectionString);
            var parsed = ManagementApi.Parse(amqp, StandardPort);
            var failure = Assert.IsType<Result<ManagementApi, string>.Failure>(parsed);
            Assert.Equal(expectedError, failure.Error);
        }
    }

    public sealed class BuildAuthorization
    {
        [Fact]
        public void Credentials_BecomeABasicHeader()
        {
            var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
            var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
            var header = api.BuildAuthorization();
            Assert.Equal("Basic", header.Scheme);
            Assert.Equal("YWRtaW46c2VjcmV0", header.Parameter); // base64 of "admin:secret"
        }
    }

    public new sealed class ToString
    {
        [Fact]
        public void Password_IsLeftOut()
        {
            var connectionString = ParseAmqp("amqp://admin:secret@localhost:5672");
            var api = ManagementApi.Parse(connectionString, StandardPort).OrThrow();
            var shown = $"{api}";
            Assert.DoesNotContain("secret", shown);
            Assert.Equal("http://localhost:15672/api (vhost '/', user 'admin')", shown);
        }
    }
}
