using PerformanceTester.EventPublishing.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.EventPublishing.CloudEvents;

/// <summary>
/// What the published events are made of: the devices, and the status changes between which a device moves.
/// The publisher picks one of each at random for every event.
/// </summary>
internal static class StatusChanges
{
    private static readonly InstrumentStatus Idle = new InstrumentStatus.Idle();
    private static readonly InstrumentStatus Running = new InstrumentStatus.Running();
    private static readonly InstrumentStatus Error = new InstrumentStatus.Error();

    /// <summary>The 999 devices, <c>DEVICE-001</c> to <c>DEVICE-999</c>.</summary>
    public static IReadOnlyList<DeviceId> DeviceIds { get; } = Enumerable.Range(1, 999).Select(ToDeviceId).ToArray();

    /// <summary>Every change between two different statuses: six transitions.</summary>
    public static IReadOnlyList<StatusTransition> Transitions { get; } =
    [
        new(Idle, Running),
        new(Running, Idle),
        new(Idle, Error),
        new(Error, Idle),
        new(Running, Error),
        new(Error, Running),
    ];

    // DEVICE- followed by a zero-padded index always matches DEVICE-NNN.
    private static DeviceId ToDeviceId(int index) => DeviceId.Parse($"DEVICE-{index:D3}").OrThrow();
}
