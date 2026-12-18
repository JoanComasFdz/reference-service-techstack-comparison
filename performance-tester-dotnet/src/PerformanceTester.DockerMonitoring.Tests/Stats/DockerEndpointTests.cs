using PerformanceTester.DockerMonitoring.Stats;

namespace PerformanceTester.DockerMonitoring.Tests.Stats;

public sealed class DockerEndpointTests
{
    private const string DesktopSocket = "/Users/me/.docker/run/docker.sock";

    [Fact]
    public void Choose_OnWindows_ShouldBeTheNamedPipe()
    {
        var expected = new Uri("npipe://./pipe/docker_engine");

        var endpoint = DockerEndpoint.Choose(true, false, DesktopSocket, true);
        Assert.Equal(expected, endpoint);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Choose_WhenTheDefaultSocketExistsOrNeitherDoes_ShouldBeTheDefaultSocket(bool defaultExists, bool desktopExists)
    {
        var expected = new Uri("unix:///var/run/docker.sock");

        var endpoint = DockerEndpoint.Choose(false, defaultExists, DesktopSocket, desktopExists);
        Assert.Equal(expected, endpoint);
    }

    [Fact]
    public void Choose_WhenOnlyDockerDesktopsSocketExists_ShouldBeThatSocket()
    {
        var expected = new Uri("unix:///Users/me/.docker/run/docker.sock");

        var endpoint = DockerEndpoint.Choose(false, false, DesktopSocket, true);
        Assert.Equal(expected, endpoint);
    }
}
