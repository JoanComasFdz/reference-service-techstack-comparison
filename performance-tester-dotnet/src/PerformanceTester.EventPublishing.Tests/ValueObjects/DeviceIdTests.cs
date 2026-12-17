using PerformanceTester.EventPublishing.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.EventPublishing.Tests.ValueObjects;

public sealed class DeviceIdTests
{
    [Theory]
    [InlineData("DEVICE-001", "DEVICE-001")]
    [InlineData("DEVICE-999", "DEVICE-999")]
    [InlineData("DEVICE-1234", "DEVICE-1234")]
    [InlineData("  DEVICE-042  ", "DEVICE-042")]
    public void Parse_WhenTheFormatMatches_ShouldSucceedTrimmed(string value, string expected)
    {
        var deviceId = DeviceId.Parse(value).OrThrow();
        Assert.Equal(expected, deviceId.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("device-001")]
    [InlineData("DEVICE-")]
    [InlineData("DEVICE-12a")]
    [InlineData("SENSOR-001")]
    [InlineData("DEVICE-001-extra")]
    public void Parse_WhenTheFormatDoesNotMatch_ShouldFail(string value)
    {
        var parsed = DeviceId.Parse(value);
        Assert.IsType<Result<DeviceId, string>.Failure>(parsed);
    }

    [Fact]
    public void Parse_WhenEmpty_ShouldSayItCannotBeEmpty()
    {
        var parsed = DeviceId.Parse("");
        var failure = Assert.IsType<Result<DeviceId, string>.Failure>(parsed);
        Assert.Equal("Device ID cannot be empty", failure.Error);
    }

    [Fact]
    public void Parse_WhenTheFormatIsWrong_ShouldShowTheExpectedFormat()
    {
        var parsed = DeviceId.Parse("SENSOR-001");
        var failure = Assert.IsType<Result<DeviceId, string>.Failure>(parsed);
        Assert.Equal("Device ID must match DEVICE-NNN (got 'SENSOR-001')", failure.Error);
    }
}
