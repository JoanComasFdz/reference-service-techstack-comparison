using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Process information for resource metrics JSON serialization.
/// Property order (pid, name, port) matches Python output format.
/// </summary>
internal sealed record ProcessInfoJson
{
    public required int Pid { get; init; }
    public required string Name { get; init; }
    public required int Port { get; init; }
}
