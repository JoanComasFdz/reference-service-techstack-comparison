using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.Warmup;

namespace PerformanceTester.Orchestration.Tests.Warmup;

public sealed class WarmupCostTests
{
    private static IReadOnlyList<WarmupBatch> Batches(params double[] seconds) => [.. seconds.Select(Batch)];

    private static WarmupBatch Batch(double seconds)
    {
        var took = TimeSpan.FromSeconds(seconds);
        return new WarmupBatch(500, took);
    }

    [Fact]
    public void Of_WhenAtFullSpeedFromTheFirstBatch_ShouldLoseNothing()
    {
        var batches = Batches(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

        var expected = new WarmupCost(0, 0);

        var cost = WarmupCost.Of(batches);
        Assert.Equal(expected, cost);
    }

    [Fact]
    public void Of_ShouldBeTheTimeTakenMinusTheTimeAtFullSpeed()
    {
        // Full speed is 500 events/s (the last 6 batches take 1 s): 6,000 events take 12 s at full speed, they took 15 s.
        var batches = Batches(3, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);
        var expected = new WarmupCost(3, 0);

        var cost = WarmupCost.Of(batches);
        Assert.Equal(expected, cost);
    }

    [Fact]
    public void Of_WhenTheSteadyBatchesVary_ShouldGiveAMarginThatGrowsWithTheBatchesRun()
    {
        // The last 6 batches vary by ±0.1 s around 1 s: what's lost is noise, within the margin.
        var twelve = Batches(1, 1, 1, 1, 1, 1, 0.9, 1.1, 0.9, 1.1, 0.9, 1.1);
        var eighteen = Batches(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0.9, 1.1, 0.9, 1.1, 0.9, 1.1);

        var shorter = WarmupCost.Of(twelve)!;
        var longer = WarmupCost.Of(eighteen)!;
        Assert.True(Math.Abs(shorter.LostSeconds) < shorter.MarginSeconds, $"{shorter.LostSeconds} should be within ±{shorter.MarginSeconds}");
        Assert.Equal(shorter.MarginSeconds * Math.Sqrt(18.0 / 12.0), longer.MarginSeconds, 9);
    }

    [Fact]
    public void Of_WithFewerThanTwoWindowsOfBatches_ShouldBeUnknown()
    {
        var batches = Batches(2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

        var cost = WarmupCost.Of(batches);
        Assert.Null(cost);
    }

    [Fact]
    public void Of_WithNoBatch_ShouldBeUnknown()
    {
        // A skipped warmup (--warmup-events 0 or --warmup-api-calls 0) measured nothing: it mustn't read as 0 s lost.
        var cost = WarmupCost.Of([]);
        Assert.Null(cost);
    }
}
