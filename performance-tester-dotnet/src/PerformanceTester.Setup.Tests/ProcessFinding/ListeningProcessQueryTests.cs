using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ProcessFinding;

namespace PerformanceTester.Setup.Tests.ProcessFinding;

public sealed class ListeningProcessQueryTests
{
    private static readonly Port Port8094 = Port.Parse(8094).OrThrow();
    private static readonly ListeningProcessQuery Lsof = new ListeningProcessQuery.Lsof(Port8094);
    private static readonly ListeningProcessQuery Ss = new ListeningProcessQuery.Ss(Port8094);
    private static readonly ListeningProcessQuery GetNetTcpConnection = new ListeningProcessQuery.GetNetTcpConnection(Port8094);

    private static Option<ProcessId> ToPid(int value)
    {
        var processId = ProcessId.Parse(value).OrThrow();
        return new Option<ProcessId>.Some(processId);
    }

    private static readonly Option<ProcessId> NoPid = new Option<ProcessId>.None();

    [Fact]
    public void For_OnLinux_ShouldTryLsofThenSs()
    {
        var linux = new SupportedPlatform.Linux();
        ListeningProcessQuery[] lsofThenSs = [Lsof, Ss];

        var queries = ListeningProcessQuery.Choose(linux, Port8094);
        Assert.Equal(lsofThenSs, queries);
    }

    [Fact]
    public void For_OnWindows_ShouldAskGetNetTcpConnection()
    {
        var windows = new SupportedPlatform.Windows();
        ListeningProcessQuery[] getNetTcpConnection = [GetNetTcpConnection];

        var queries = ListeningProcessQuery.Choose(windows, Port8094);
        Assert.Equal(getNetTcpConnection, queries);
    }

    [Fact]
    public void Commands_ShouldNameThePort()
    {
        Assert.Equal("lsof", Lsof.FileName);
        Assert.Equal("-tiTCP:8094 -sTCP:LISTEN", Lsof.Arguments);
        Assert.Equal("ss", Ss.FileName);
        Assert.Equal("-tlnp sport = :8094", Ss.Arguments);
        Assert.Equal("powershell.exe", GetNetTcpConnection.FileName);
        Assert.Contains("Get-NetTCPConnection -LocalPort 8094 -State Listen", GetNetTcpConnection.Arguments);
    }

    [Theory]
    [InlineData("4242\n", 4242)]
    [InlineData("4242\n4243\n", 4242)]
    [InlineData("  4242  \n", 4242)]
    public void ParseOutput_ForLsof_ShouldTakeTheFirstPid(string printed, int expected)
    {
        var expectedPid = ToPid(expected);

        var parsed = Lsof.ParseOutput(printed);
        Assert.Equal(expectedPid, parsed);
    }

    [Fact]
    public void ParseOutput_ForSs_ShouldReadThePidField()
    {
        const string printed = """
            State  Recv-Q Send-Q Local Address:Port Peer Address:Port Process
            LISTEN 0      512          0.0.0.0:8094      0.0.0.0:*     users:(("goReferenceServ",pid=31337,fd=7))
            """;
        var expected = ToPid(31337);

        var parsed = Ss.ParseOutput(printed);
        Assert.Equal(expected, parsed);
    }

    [Fact]
    public void ParseOutput_ForGetNetTcpConnection_ShouldReadTheOwningProcess()
    {
        var expected = ToPid(5120);

        var parsed = GetNetTcpConnection.ParseOutput("5120\r\n");
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData("")]            // nothing printed
    [InlineData("  \n")]
    [InlineData("not a pid\n")]
    [InlineData("0\n")]         // not a valid process ID
    [InlineData("-5\n")]
    public void ParseOutput_ForLsof_WhenThereIsNoValidPid_ShouldBeNone(string printed)
    {
        var parsed = Lsof.ParseOutput(printed);
        Assert.Equal(NoPid, parsed);
    }

    [Fact]
    public void ParseOutput_ForSs_WithoutAPidField_ShouldBeNone()
    {
        // ss prints the header only when nothing listens, and no users column without root.
        const string headerOnly = "State Recv-Q Send-Q Local Address:Port Peer Address:Port Process\n";
        var parsed = Ss.ParseOutput(headerOnly);
        Assert.Equal(NoPid, parsed);
    }
}
