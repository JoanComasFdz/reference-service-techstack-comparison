using System.Text.RegularExpressions;
using Dunet;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ProcessFinding;

/// <summary>
/// A command that asks the operating system which process listens on a port, and how to read its answer.
/// Describes the command; <see cref="ServiceDiscovery"/> runs it with
/// <see cref="Infrastructure.Commands.CommandRunner"/>.
/// </summary>
[Union]
internal partial record ListeningProcessQuery
{
    /// <summary>
    /// <c>lsof -tiTCP:PORT -sTCP:LISTEN</c>: prints the IDs of the processes listening on the port, one per line.
    /// Without the state filter lsof lists the clients connected to the port too, and the first ID could be one.
    /// </summary>
    partial record Lsof(Port Port);

    /// <summary><c>ss -tlnp sport = :PORT</c>: prints the listening socket, with <c>pid=NNN</c> in its users column.</summary>
    partial record Ss(Port Port);

    /// <summary>PowerShell's <c>Get-NetTCPConnection -State Listen</c>: prints the owning process ID of the listening socket.</summary>
    partial record GetNetTcpConnection(Port Port);

    /// <summary>
    /// The commands to try on <paramref name="platform"/>, in order: on Linux <c>lsof</c>, then <c>ss</c> (lsof is
    /// missing from some minimal images); on Windows <c>Get-NetTCPConnection</c>.
    /// </summary>
    public static IReadOnlyList<ListeningProcessQuery> Choose(SupportedPlatform platform, Port port) =>
        platform.Match<IReadOnlyList<ListeningProcessQuery>>(
            windows: _ => [new GetNetTcpConnection(port)],
            linux: _ => [new Lsof(port), new Ss(port)]);

    /// <summary>The program to run.</summary>
    public string FileName =>
        Match(
            lsof => "lsof",
            ss => "ss",
            getNetTcpConnection => "powershell.exe");

    /// <summary>Its arguments.</summary>
    public string Arguments =>
        Match(
            lsof => $"-tiTCP:{lsof.Port} -sTCP:LISTEN",
            ss => $"-tlnp sport = :{ss.Port}",
            getNetTcpConnection => $"-NoProfile -Command \"Get-NetTCPConnection -LocalPort {getNetTcpConnection.Port} -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty OwningProcess\"");

    /// <summary>
    /// The process ID in what the command printed when it succeeded, or <c>None</c> when it printed nothing, or
    /// something that isn't a valid process ID.
    /// </summary>
    public Option<ProcessId> ParseOutput(string text) =>
        Match(
            lsof => ParseFirstLine(text),
            ss => ParsePidField(text),
            getNetTcpConnection => ParseFirstLine(text));

    private static Option<ProcessId> ParseFirstLine(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 0 ? ToProcessId(lines[0]) : new Option<ProcessId>.None();
    }

    private static Option<ProcessId> ParsePidField(string text)
    {
        var match = PidPattern().Match(text);
        return match.Success ? ToProcessId(match.Groups[1].Value) : new Option<ProcessId>.None();
    }

    // The text comes from another program: it may not be a number, or not a valid process ID.
    private static Option<ProcessId> ToProcessId(string text)
    {
        return int.TryParse(text, out var number)
            ? ProcessId.Parse(number).Match<Option<ProcessId>>(
                valid => new Option<ProcessId>.Some(valid.Value),
                invalid => new Option<ProcessId>.None())
            : new Option<ProcessId>.None();
    }

    [GeneratedRegex(@"pid=(\d+)")]
    private static partial Regex PidPattern();
}
