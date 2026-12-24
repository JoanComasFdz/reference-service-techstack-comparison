using PerformanceTester.EventPublishing.CloudEvents;

namespace PerformanceTester.EventPublishing.Tests.CloudEvents;

public sealed class StatusChangesTests
{
    [Fact]
    public void DeviceIds_ShouldBeDevice001ToDevice999()
    {
        var indexes = Enumerable.Range(0, StatusChanges.DeviceCount);
        var values = indexes.Select(StatusChanges.FormatDeviceId).ToList();
        Assert.Equal(999, values.Count);
        Assert.Equal("DEVICE-001", values[0]);
        Assert.Equal("DEVICE-999", values[^1]);
        Assert.Equal(values.Count, values.Distinct().Count());
    }

    [Fact]
    public void Transitions_ShouldBeEveryChangeBetweenTwoDifferentStatuses()
    {
        var pairs = StatusChanges.Transitions
            .Select(transition => $"{transition.Previous}->{transition.Current}")
            .Order()
            .ToList();
        string[] expected =
        [
            "ERROR->IDLE",
            "ERROR->RUNNING",
            "IDLE->ERROR",
            "IDLE->RUNNING",
            "RUNNING->ERROR",
            "RUNNING->IDLE",
        ];
        Assert.Equal(expected, pairs);
    }
}
