using System.Net.Http.Headers;
using System.Text;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.Queues;

/// <summary>
/// Where and how to call the RabbitMQ Management HTTP API for one vhost, worked out from the AMQP connection string.
/// </summary>
internal sealed record ManagementApi
{
    private ManagementApi(Uri baseUrl, string user, string password, string vhost)
    {
        BaseUrl = baseUrl;
        User = user;
        Password = password;
        Vhost = vhost;
    }

    /// <summary>The API root, such as <c>http://localhost:15672/api</c>.</summary>
    public Uri BaseUrl { get; }

    /// <summary>The user name from the connection string.</summary>
    public string User { get; }

    /// <summary>The password from the connection string.</summary>
    public string Password { get; }

    /// <summary>The vhost from the connection string's path, <c>/</c> when it has none.</summary>
    public string Vhost { get; }

    /// <summary>
    /// Works out the API from <paramref name="connectionString"/> (<c>amqp://user:password@host:port/vhost</c>), on
    /// the same host at <paramref name="managementPort"/>. Fails when the connection string has no user and password.
    /// </summary>
    public static Result<ManagementApi, string> Parse(RabbitMqConnectionString connectionString, Port managementPort)
    {
        var amqp = connectionString.ToUri();
        var credentials = amqp.UserInfo.Split(':', 2);
        if (credentials.Length != 2)
        {
            return new Result<ManagementApi, string>.Failure(
                "RabbitMQ connection string must include a user and a password (amqp://user:password@host)");
        }

        var baseUrl = new Uri($"http://{amqp.Host}:{managementPort.Value}/api");
        // The connection string escapes them (Uri.EscapeDataString); the API wants them as they are.
        var user = Uri.UnescapeDataString(credentials[0]);
        var password = Uri.UnescapeDataString(credentials[1]);
        var path = Uri.UnescapeDataString(amqp.AbsolutePath);
        var vhost = path is "" or "/" ? "/" : path.TrimStart('/');
        var api = new ManagementApi(baseUrl, user, password, vhost);
        return new Result<ManagementApi, string>.Success(api);
    }

    /// <summary>The URL listing the vhost's queues.</summary>
    public Uri BuildQueuesUrl()
    {
        var vhost = Uri.EscapeDataString(Vhost);
        return new Uri($"{BaseUrl}/queues/{vhost}");
    }

    /// <summary>The URL whose DELETE empties <paramref name="queueName"/>.</summary>
    public Uri BuildPurgeUrl(string queueName)
    {
        var vhost = Uri.EscapeDataString(Vhost);
        var queue = Uri.EscapeDataString(queueName);
        return new Uri($"{BaseUrl}/queues/{vhost}/{queue}/contents");
    }

    /// <summary>The <c>Authorization: Basic …</c> header for <see cref="User"/> and <see cref="Password"/>.</summary>
    public AuthenticationHeaderValue BuildAuthorization()
    {
        var credentials = Encoding.UTF8.GetBytes($"{User}:{Password}");
        var token = Convert.ToBase64String(credentials);
        return new AuthenticationHeaderValue("Basic", token);
    }

    /// <summary>The API root, vhost and user; never the password.</summary>
    public override string ToString() => $"{BaseUrl} (vhost '{Vhost}', user '{User}')";
}
