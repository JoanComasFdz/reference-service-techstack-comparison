using System.Text.RegularExpressions;
using Dunet;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.ProcessFinding;

/// <summary>
/// A command that asks the operating system which process listens on a port, and how to read its answer.
/// Describes the command; <see cref="ServiceDiscovery"/> runs it.
/// </summary>
[Union]
internal partial record ListeningProcessQuery
{
    /// <summary><c>lsof -ti :PORT</c>: prints the process IDs, one per line.</summary>
    partial record Lsof(Port Port);

    /// <summary><c>ss -tlnp sport = :PORT</c>: prints the listening socket, with <c>pid=NNN</c> in its users column.</summary>
    partial record Ss(Port Port);

    /// <summary>PowerShell's <c>Get-NetTCPConnection</c>: prints the owning process ID.</summary>
    partial record GetNetTcpConnection(Port Port);

    /// <summary>
    /// The commands to try on <paramref name="platform"/>, in order: on Linux <c>lsof</c>, then <c>ss</c> (lsof is
    /// missing from some minimal images); on macOS <c>lsof</c>; on Windows <c>Get-NetTCPConnection</c>.
    /// </summary>
    public static IReadOnlyList<ListeningProcessQuery> For(SupportedPlatform platform, Port port) =>
        platform.Match<IReadOnlyList<ListeningProcessQuery>>(
            windows: _ => [new GetNetTcpConnection(port)],
            linux: _ => [new Lsof(port), new Ss(port)],
            macOS: _ => [new Lsof(port)]);

    /// <summary>The program to run.</summary>
    public string FileName =>
        Match(
            lsof => "lsof",
            ss => "ss",
            getNetTcpConnection => "powershell.exe");

    /// <summary>Its arguments.</summary>
    public string Arguments =>
        Match(
            lsof => $"-ti :{lsof.Port}",
            ss => $"-tlnp sport = :{ss.Port}",
            getNetTcpConnection => $"-NoProfile -Command \"Get-NetTCPConnection -LocalPort {getNetTcpConnection.Port} -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty OwningProcess\"");

    /// <summary>
    /// The process ID in what the command printed, or <c>None</c> when it failed (a non-zero exit code), printed
    /// nothing, or printed something that isn't a valid process ID.
    /// </summary>
    public Option<ProcessId> ParseOutput(CommandOutput output)
    {
        if (output.ExitCode != 0)
        {
            return new Option<ProcessId>.None();
        }

        var text = output.StandardOutput;
        return Match(
            lsof => FirstLine(text),
            ss => PidField(text),
            getNetTcpConnection => FirstLine(text));
    }

    private static Option<ProcessId> FirstLine(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 0 ? ToProcessId(lines[0]) : new Option<ProcessId>.None();
    }

    private static Option<ProcessId> PidField(string text)
    {
        var match = PidPattern().Match(text);
        return match.Success ? ToProcessId(match.Groups[1].Value) : new Option<ProcessId>.None();
    }

    // The text comes from another program: it may not be a number, or not a valid process ID.
    private static Option<ProcessId> ToProcessId(string text) =>
        int.TryParse(text, out var number)
            ? ProcessId.Parse(number).Match<Option<ProcessId>>(
                valid => new Option<ProcessId>.Some(valid.Value),
                invalid => new Option<ProcessId>.None())
            : new Option<ProcessId>.None();

    [GeneratedRegex(@"pid=(\d+)")]
    private static partial Regex PidPattern();
}
