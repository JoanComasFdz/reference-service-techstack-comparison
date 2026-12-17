using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using PerformanceTester.EventPublishing.ValueObjects;

namespace PerformanceTester.EventPublishing.CloudEvents;

/// <summary>
/// Builds the <c>instrument.status.changed</c> event the reference services consume (CloudEvents v1.0), and
/// serializes it to JSON.
/// </summary>
internal static class InstrumentStatusChangedEvent
{
    /// <summary>The CloudEvents <c>type</c> of the event.</summary>
    public const string Type = "instrument.status.changed";

    private const string ContentType = "application/json";

    private static readonly Uri Source = new("urn:uuid:dotnet-performance-tester");
    private static readonly Uri Schema = new("https://github.com/jcomasfz/performance-tester/schemas/instrument-status-changed-v1.json");
    private static readonly CloudEventFormatter Formatter = new JsonEventFormatter();

    /// <summary>
    /// The event for <paramref name="deviceId"/> moving through <paramref name="transition"/>, with the event ID
    /// <paramref name="id"/>, happening at <paramref name="time"/>.
    /// </summary>
    public static CloudEvent Create(DeviceId deviceId, StatusTransition transition, Guid id, DateTimeOffset time)
    {
        var eventId = id.ToString();
        var previousStatus = transition.Previous.ToValue();
        var currentStatus = transition.Current.ToValue();
        var timestamp = time.ToString("O");
        var data = new
        {
            deviceId = deviceId.Value,
            previousStatus,
            currentStatus,
            timestamp,
        };
        return new CloudEvent
        {
            Id = eventId,
            Source = Source,
            Type = Type,
            Time = time,
            DataContentType = ContentType,
            DataSchema = Schema,
            Data = data,
        };
    }

    /// <summary>The event as a structured-mode JSON message body.</summary>
    public static ReadOnlyMemory<byte> Serialize(CloudEvent cloudEvent) => Formatter.EncodeStructuredModeMessage(cloudEvent, out _);
}
