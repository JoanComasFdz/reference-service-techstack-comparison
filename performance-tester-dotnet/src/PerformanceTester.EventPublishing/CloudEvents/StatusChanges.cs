namespace PerformanceTester.EventPublishing.CloudEvents;

/// <summary>
/// What the published events are made of: the devices, and the status changes between which a device moves.
/// The publisher picks one of each for every event, at random from a fixed seed.
/// </summary>
internal static class StatusChanges
{
    /// <summary>The number of devices, <c>DEVICE-001</c> to <c>DEVICE-999</c>.</summary>
    public const int DeviceCount = 999;

    /// <summary>Every change between two different statuses (<c>IDLE</c>, <c>RUNNING</c>, <c>ERROR</c>): six transitions.</summary>
    public static IReadOnlyList<(string Previous, string Current)> Transitions { get; } =
    [
        ("IDLE", "RUNNING"),
        ("RUNNING", "IDLE"),
        ("IDLE", "ERROR"),
        ("ERROR", "IDLE"),
        ("RUNNING", "ERROR"),
        ("ERROR", "RUNNING"),
    ];

    /// <summary>The ID of the device at <paramref name="index"/>, 0 to <see cref="DeviceCount"/> - 1: <c>DEVICE-001</c> for 0.</summary>
    public static string FormatDeviceId(int index) => $"DEVICE-{index + 1:D3}";
}
