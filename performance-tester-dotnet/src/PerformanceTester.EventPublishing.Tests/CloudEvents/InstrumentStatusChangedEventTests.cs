using System.Text.Json;
using PerformanceTester.EventPublishing.CloudEvents;
using PerformanceTester.EventPublishing.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.EventPublishing.Tests.CloudEvents;

public sealed class InstrumentStatusChangedEventTests
{
    private static readonly DeviceId Device042 = DeviceId.Parse("DEVICE-042").OrThrow();
    private static readonly InstrumentStatus Idle = new InstrumentStatus.Idle();
    private static readonly InstrumentStatus Running = new InstrumentStatus.Running();
    private static readonly StatusTransition IdleToRunning = new(Idle, Running);
    private static readonly Guid Id = new("6f1c2b0e-8a4d-4c3e-9b7a-1d2e3f405162");
    private static readonly DateTimeOffset Time = new(2026, 12, 17, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ShouldFillTheCloudEventAttributes()
    {
        var cloudEvent = InstrumentStatusChangedEvent.Create(Device042, IdleToRunning, Id, Time);
        Assert.Equal("6f1c2b0e-8a4d-4c3e-9b7a-1d2e3f405162", cloudEvent.Id);
        Assert.Equal("instrument.status.changed", cloudEvent.Type);
        var source = cloudEvent.Source?.ToString();
        Assert.Equal("urn:uuid:dotnet-performance-tester", source);
        Assert.Equal(Time, cloudEvent.Time);
        Assert.Equal("application/json", cloudEvent.DataContentType);
        Assert.True(cloudEvent.IsValid);
    }

    [Fact]
    public void Serialize_ShouldWriteTheDataTheReferenceServicesRead()
    {
        var cloudEvent = InstrumentStatusChangedEvent.Create(Device042, IdleToRunning, Id, Time);
        var body = InstrumentStatusChangedEvent.Serialize(cloudEvent);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var data = root.GetProperty("data");
        Assert.Equal("1.0", root.GetProperty("specversion").GetString());
        Assert.Equal("instrument.status.changed", root.GetProperty("type").GetString());
        Assert.Equal("DEVICE-042", data.GetProperty("deviceId").GetString());
        Assert.Equal("IDLE", data.GetProperty("previousStatus").GetString());
        Assert.Equal("RUNNING", data.GetProperty("currentStatus").GetString());
        Assert.Equal("2026-12-17T10:30:00.0000000+00:00", data.GetProperty("timestamp").GetString());
    }

    [Fact]
    public void Create_WithTheSameInputs_ShouldSerializeTheSame()
    {
        var first = InstrumentStatusChangedEvent.Create(Device042, IdleToRunning, Id, Time);
        var second = InstrumentStatusChangedEvent.Create(Device042, IdleToRunning, Id, Time);
        var firstBody = InstrumentStatusChangedEvent.Serialize(first).ToArray();
        var secondBody = InstrumentStatusChangedEvent.Serialize(second).ToArray();
        Assert.Equal(firstBody, secondBody);
    }
}
