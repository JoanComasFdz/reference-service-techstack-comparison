using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Where the tester read the machine's RAM or disks, as the report file writes it (<c>"this_machine"</c>,
/// <c>"windows_host"</c>, <c>"wsl"</c>).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<HardwareSource>))]
public enum HardwareSource
{
    /// <summary>The machine the tester ran on, on Windows or on Linux outside WSL.</summary>
    [JsonStringEnumMemberName("this_machine")]
    ThisMachine,

    /// <summary>The Windows host, asked from WSL2.</summary>
    [JsonStringEnumMemberName("windows_host")]
    WindowsHost,

    /// <summary>WSL itself: under WSL2, its virtual machine's share, not the host's hardware.</summary>
    [JsonStringEnumMemberName("wsl")]
    Wsl,
}
