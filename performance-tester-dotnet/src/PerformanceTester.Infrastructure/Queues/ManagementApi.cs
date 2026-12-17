using System.Net.Http.Headers;
using System.Text;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Queues;

/// <summary>
/// Where and how to call the RabbitMQ Management HTTP API for one vhost, worked out from the AMQP connection string.
/// </summary>
/// <param name="BaseUrl">The API root, such as <c>http://localhost:15672/api</c>.</param>
/// <param name="User">The user name from the connection string.</param>
/// <param name="Password">The password from the connection string.</param>
/// <param name="Vhost">The vhost from the connection string's path, <c>/</c> when it has none.</param>
internal sealed record ManagementApi(Uri BaseUrl, string User, string Password, string Vhost)
{
    private const int StandardAmqpPort = 5672;
    private const int StandardManagementPort = 15672;

    /// <summary>
    /// Parses <paramref name="amqpConnectionString"/> (<c>amqp://user:password@host:port/vhost</c>). The management
    /// port is <paramref name="managementPort"/> when given, otherwise inferred from the AMQP port (see
    /// <see cref="InferManagementPort"/>). Fails when the string isn't an absolute URI with a user and a password.
    /// </summary>
    public static Result<ManagementApi, string> Parse(string amqpConnectionString, Option<Port> managementPort)
    {
        if (!Uri.TryCreate(amqpConnectionString, UriKind.Absolute, out var amqp))
        {
            return new Result<ManagementApi, string>.Failure("RabbitMQ connection string must be an absolute URI");
        }

        var credentials = amqp.UserInfo.Split(':', 2);
        if (credentials.Length != 2)
        {
            return new Result<ManagementApi, string>.Failure(
                "RabbitMQ connection string must include a user and a password (amqp://user:password@host)");
        }

        var port = managementPort.Match(
            given => given.Value.Value,
            inferred => InferManagementPort(amqp.Port));
        var baseUrl = new Uri($"http://{amqp.Host}:{port}/api");
        // The connection string escapes them (Uri.EscapeDataString); the API wants them as they are.
        var user = Uri.UnescapeDataString(credentials[0]);
        var password = Uri.UnescapeDataString(credentials[1]);
        var path = Uri.UnescapeDataString(amqp.AbsolutePath);
        var vhost = path is "" or "/" ? "/" : path.TrimStart('/');
        var api = new ManagementApi(baseUrl, user, password, vhost);
        return new Result<ManagementApi, string>.Success(api);
    }

    /// <summary>
    /// The management port for an AMQP port: 15672 for the standard 5672 and for anything unknown; the AMQP port + 1
    /// for 20000–29999, where the test containers map AMQP to 20001 and the API to 20002.
    /// </summary>
    public static int InferManagementPort(int amqpPort) =>
        amqpPort switch
        {
            StandardAmqpPort => StandardManagementPort,
            >= 20000 and < 30000 => amqpPort + 1,
            _ => StandardManagementPort,
        };

    /// <summary>The URL listing the vhost's queues.</summary>
    public Uri QueuesUrl()
    {
        var vhost = Uri.EscapeDataString(Vhost);
        return new Uri($"{BaseUrl}/queues/{vhost}");
    }

    /// <summary>The URL whose DELETE empties <paramref name="queueName"/>.</summary>
    public Uri PurgeUrl(string queueName)
    {
        var vhost = Uri.EscapeDataString(Vhost);
        var queue = Uri.EscapeDataString(queueName);
        return new Uri($"{BaseUrl}/queues/{vhost}/{queue}/contents");
    }

    /// <summary>The <c>Authorization: Basic …</c> header for <see cref="User"/> and <see cref="Password"/>.</summary>
    public AuthenticationHeaderValue Authorization()
    {
        var credentials = Encoding.UTF8.GetBytes($"{User}:{Password}");
        var token = Convert.ToBase64String(credentials);
        return new AuthenticationHeaderValue("Basic", token);
    }

    /// <summary>The API root, vhost and user; never the password.</summary>
    public override string ToString() => $"{BaseUrl} (vhost '{Vhost}', user '{User}')";
}
