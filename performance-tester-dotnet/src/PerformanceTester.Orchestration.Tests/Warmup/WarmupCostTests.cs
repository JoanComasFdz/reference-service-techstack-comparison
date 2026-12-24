using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.Warmup;

namespace PerformanceTester.Orchestration.Tests.Warmup;

public sealed class WarmupCostTests
{
    private static IReadOnlyList<WarmupBatch> BuildBatches(params double[] seconds) => [.. seconds.Select(BuildBatch)];

    private static WarmupBatch BuildBatch(double seconds)
    {
        var took = TimeSpan.FromSeconds(seconds);
        return new WarmupBatch(500, took);
    }

    public sealed class Calculate
    {
        [Fact]
        public void AtFullSpeedFromTheFirstBatch_LosesNothing()
        {
            var batches = BuildBatches(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

            var lostNothing = new WarmupCost(0, 0);
            var expected = new Option<WarmupCost>.Some(lostNothing);

            var cost = WarmupCost.Calculate(batches);
            Assert.Equal(expected, cost);
        }

        [Fact]
        public void ASlowStart_IsTheTimeTakenMinusTheTimeAtFullSpeed()
        {
            // Full speed is 500 events/s (the last 6 batches take 1 s): 6,000 events take 12 s at full speed, they took 15 s.
            var batches = BuildBatches(3, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);
            var lostThreeSeconds = new WarmupCost(3, 0);
            var expected = new Option<WarmupCost>.Some(lostThreeSeconds);

            var cost = WarmupCost.Calculate(batches);
            Assert.Equal(expected, cost);
        }

        [Fact]
        public void TheSteadyBatchesVary_GivesAMarginThatGrowsWithTheBatchesRun()
        {
            // The last 6 batches vary by ±0.1 s around 1 s: what's lost is noise, within the margin.
            var twelve = BuildBatches(1, 1, 1, 1, 1, 1, 0.9, 1.1, 0.9, 1.1, 0.9, 1.1);
            var eighteen = BuildBatches(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0.9, 1.1, 0.9, 1.1, 0.9, 1.1);

            var measuredShorter = WarmupCost.Calculate(twelve);
            var measuredLonger = WarmupCost.Calculate(eighteen);
            var shorter = Assert.IsType<Option<WarmupCost>.Some>(measuredShorter).Value;
            var longer = Assert.IsType<Option<WarmupCost>.Some>(measuredLonger).Value;
            Assert.True(Math.Abs(shorter.LostSeconds) < shorter.MarginSeconds, $"{shorter.LostSeconds} should be within ±{shorter.MarginSeconds}");
            Assert.Equal(shorter.MarginSeconds * Math.Sqrt(18.0 / 12.0), longer.MarginSeconds, 9);
        }

        [Fact]
        public void FewerThanTwoWindowsOfBatches_IsUnknown()
        {
            var batches = BuildBatches(2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

            var cost = WarmupCost.Calculate(batches);
            Assert.IsType<Option<WarmupCost>.None>(cost);
        }

        [Fact]
        public void NoBatch_IsUnknown()
        {
            // A skipped warmup (--warmup-events 0 or --warmup-api-calls 0) measured nothing: it mustn't read as 0 s lost.
            var cost = WarmupCost.Calculate([]);
            Assert.IsType<Option<WarmupCost>.None>(cost);
        }
    }
}
