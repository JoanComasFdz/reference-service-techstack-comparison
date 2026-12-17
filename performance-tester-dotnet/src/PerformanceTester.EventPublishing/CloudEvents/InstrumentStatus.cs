using Dunet;

namespace PerformanceTester.EventPublishing.CloudEvents;

/// <summary>
/// The status of an instrument, as published in the events.
/// </summary>
[Union]
internal partial record InstrumentStatus
{
    /// <summary>The device is idle.</summary>
    partial record Idle;

    /// <summary>The device is running.</summary>
    partial record Running;

    /// <summary>The device has encountered an error.</summary>
    partial record Error;

    /// <summary>The value written in the event: <c>IDLE</c>, <c>RUNNING</c> or <c>ERROR</c>.</summary>
    public string ToValue() =>
        Match(
            idle => "IDLE",
            running => "RUNNING",
            error => "ERROR");
}
