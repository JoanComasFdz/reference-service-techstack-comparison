namespace PerformanceTester.DockerMonitoring.Stats;

/// <summary>
/// Where the local Docker daemon listens.
/// </summary>
internal static class DockerEndpoint
{
    /// <summary>The Unix socket on Linux, and on macOS while Docker Desktop's "default Docker socket" setting is on.</summary>
    public const string DefaultSocket = "/var/run/docker.sock";

    /// <summary>Docker Desktop's own socket on macOS, relative to the user's home folder.</summary>
    public const string DesktopSocket = ".docker/run/docker.sock";

    private static readonly Uri NamedPipe = new("npipe://./pipe/docker_engine");

    /// <summary>
    /// The named pipe on Windows; elsewhere <see cref="DefaultSocket"/>, or Docker Desktop's
    /// <paramref name="desktopSocket"/> when only that one exists.
    /// </summary>
    public static Uri Choose(bool onWindows, bool defaultSocketExists, string desktopSocket, bool desktopSocketExists)
    {
        if (onWindows)
        {
            return NamedPipe;
        }

        var socket = !defaultSocketExists && desktopSocketExists ? desktopSocket : DefaultSocket;
        return new Uri($"unix://{socket}");
    }
}
