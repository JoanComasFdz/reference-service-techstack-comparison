using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ProcessFinding;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ProcessFinding;

public sealed class ListeningProcessQueryTests
{
    private static readonly Port Port8094 = Port.Parse(8094).OrThrow();
    private static readonly ListeningProcessQuery Lsof = new ListeningProcessQuery.Lsof(Port8094);
    private static readonly ListeningProcessQuery Ss = new ListeningProcessQuery.Ss(Port8094);
    private static readonly ListeningProcessQuery GetNetTcpConnection = new ListeningProcessQuery.GetNetTcpConnection(Port8094);

    private static Option<ProcessId> Pid(int value)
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

        var queries = ListeningProcessQuery.For(linux, Port8094);
        Assert.Equal(lsofThenSs, queries);
    }

    [Fact]
    public void For_OnMacOS_ShouldTryLsof()
    {
        var macOS = new SupportedPlatform.MacOS();
        ListeningProcessQuery[] lsof = [Lsof];

        var queries = ListeningProcessQuery.For(macOS, Port8094);
        Assert.Equal(lsof, queries);
    }

    [Fact]
    public void For_OnWindows_ShouldAskGetNetTcpConnection()
    {
        var windows = new SupportedPlatform.Windows();
        ListeningProcessQuery[] getNetTcpConnection = [GetNetTcpConnection];

        var queries = ListeningProcessQuery.For(windows, Port8094);
        Assert.Equal(getNetTcpConnection, queries);
    }

    [Fact]
    public void Commands_ShouldNameThePort()
    {
        Assert.Equal("lsof", Lsof.FileName);
        Assert.Equal("-ti :8094", Lsof.Arguments);
        Assert.Equal("ss", Ss.FileName);
        Assert.Equal("-tlnp sport = :8094", Ss.Arguments);
        Assert.Equal("powershell.exe", GetNetTcpConnection.FileName);
        Assert.Contains("Get-NetTCPConnection -LocalPort 8094", GetNetTcpConnection.Arguments);
    }

    [Theory]
    [InlineData("4242\n", 4242)]
    [InlineData("4242\n4243\n", 4242)]
    [InlineData("  4242  \n", 4242)]
    public void ParseOutput_ForLsof_ShouldTakeTheFirstPid(string printed, int expected)
    {
        var expectedPid = Pid(expected);

        var output = new CommandOutput(0, printed);
        var parsed = Lsof.ParseOutput(output);
        Assert.Equal(expectedPid, parsed);
    }

    [Fact]
    public void ParseOutput_ForSs_ShouldReadThePidField()
    {
        const string printed = """
            State  Recv-Q Send-Q Local Address:Port Peer Address:Port Process
            LISTEN 0      512          0.0.0.0:8094      0.0.0.0:*     users:(("goReferenceServ",pid=31337,fd=7))
            """;
        var expected = Pid(31337);

        var output = new CommandOutput(0, printed);
        var parsed = Ss.ParseOutput(output);
        Assert.Equal(expected, parsed);
    }

    [Fact]
    public void ParseOutput_ForGetNetTcpConnection_ShouldReadTheOwningProcess()
    {
        var expected = Pid(5120);

        var output = new CommandOutput(0, "5120\r\n");
        var parsed = GetNetTcpConnection.ParseOutput(output);
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData(1, "4242\n")]      // lsof exits with 1 when nothing listens
    [InlineData(0, "")]            // nothing printed
    [InlineData(0, "  \n")]
    [InlineData(0, "not a pid\n")]
    [InlineData(0, "0\n")]         // not a valid process ID
    [InlineData(0, "-5\n")]
    public void ParseOutput_ForLsof_WhenThereIsNoValidPid_ShouldBeNone(int exitCode, string printed)
    {
        var output = new CommandOutput(exitCode, printed);
        var parsed = Lsof.ParseOutput(output);
        Assert.Equal(NoPid, parsed);
    }

    [Fact]
    public void ParseOutput_ForSs_WithoutAPidField_ShouldBeNone()
    {
        // ss prints the header only when nothing listens, and no users column without root.
        const string headerOnly = "State Recv-Q Send-Q Local Address:Port Peer Address:Port Process\n";
        var output = new CommandOutput(0, headerOnly);
        var parsed = Ss.ParseOutput(output);
        Assert.Equal(NoPid, parsed);
    }
}
