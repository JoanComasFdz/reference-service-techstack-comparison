using PerformanceTester.Infrastructure.Time;

namespace PerformanceTester.Infrastructure.Tests.Time;

public sealed class RunClockTests
{
    [Fact]
    public void UtcNow_ShouldNeverGoBackwards()
    {
        var previous = RunClock.UtcNow;
        for (var reading = 0; reading < 10_000; reading++)
        {
            var current = RunClock.UtcNow;
            Assert.True(current >= previous, $"Reading {reading} went back from {previous:O} to {current:O}");
            previous = current;
        }
    }

    [Fact]
    public void UtcNow_ShouldStayCloseToTheWallClock()
    {
        var clock = RunClock.UtcNow;
        var wall = DateTimeOffset.UtcNow;
        var apart = (wall - clock).Duration();
        Assert.True(apart < TimeSpan.FromSeconds(1), $"The clock is {apart} away from the wall clock");
    }

    [Fact]
    public void UtcNow_ShouldBeInUtc()
    {
        var clock = RunClock.UtcNow;
        Assert.Equal(TimeSpan.Zero, clock.Offset);
    }
}
