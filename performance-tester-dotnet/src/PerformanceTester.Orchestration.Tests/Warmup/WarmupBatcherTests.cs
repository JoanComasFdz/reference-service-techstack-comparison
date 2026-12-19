using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.Warmup;

namespace PerformanceTester.Orchestration.Tests.Warmup;

public sealed class WarmupBatcherTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    /// <summary>Runs <paramref name="plan"/> to the end, each batch taking <paramref name="took"/> of its size.</summary>
    private static BatchStep RunToEnd(WarmupPlan plan, Func<int, Result<TimeSpan, string>> took)
    {
        var step = WarmupBatcher.Start(plan);
        while (step is BatchStep.RunBatch run)
        {
            var ran = took(run.Size);
            step = WarmupBatcher.Decide(plan, run.State, run.Size, ran);
        }

        return step;
    }

    private static Result<TimeSpan, string> Steady(int size) => new Result<TimeSpan, string>.Success(OneSecond);

    private static BatchStep Stopped(int count, bool steady, TimeSpan took)
    {
        var amount = new WarmupAmount(count, steady, took);
        var outcome = new Result<WarmupAmount, string>.Success(amount);
        return new BatchStep.Stopped(outcome);
    }

    [Fact]
    public void Start_WhenTheLimitIsZero_ShouldStopAtOnce()
    {
        var plan = new WarmupPlan(0, 500, WarmupMode.UntilSteady);
        var expected = Stopped(0, steady: false, TimeSpan.Zero);

        var step = WarmupBatcher.Start(plan);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void Decide_WhenTheRateIsSteady_ShouldStopAfterTwoWindows()
    {
        var plan = new WarmupPlan(30000, 500, WarmupMode.UntilSteady);
        var expected = Stopped(6000, steady: true, TimeSpan.FromSeconds(12));

        var step = RunToEnd(plan, Steady);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void Decide_WhenFixed_ShouldRunToTheLimitEvenWhenSteady()
    {
        var plan = new WarmupPlan(10000, 500, WarmupMode.Fixed);
        var expected = Stopped(10000, steady: true, TimeSpan.FromSeconds(20));

        var step = RunToEnd(plan, Steady);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void Decide_WhenTheRateKeepsImproving_ShouldStopAtTheLimitNotSteady()
    {
        var plan = new WarmupPlan(10000, 500, WarmupMode.UntilSteady);
        var batches = 0;
        var expected = new WarmupAmount(10000, false, TimeSpan.Zero);

        var step = RunToEnd(plan, size => Faster(ref batches));
        var amount = Amount(step);
        Assert.Equal(expected, amount with { Duration = TimeSpan.Zero });
    }

    [Fact]
    public void Decide_WhenTheLimitIsNotAWholeNumberOfBatches_ShouldRunASmallerLastBatch()
    {
        var plan = new WarmupPlan(1200, 500, WarmupMode.UntilSteady);
        var sizes = new List<int>();
        var expected = Stopped(1200, steady: false, TimeSpan.FromSeconds(3));
        IReadOnlyList<int> expectedSizes = [500, 500, 200];

        var step = RunToEnd(plan, size => Recorded(sizes, size));
        Assert.Equal(expected, step);
        Assert.Equal(expectedSizes, sizes);
    }

    [Fact]
    public void Decide_WhenABatchFails_ShouldStopWithItsFailure()
    {
        var plan = new WarmupPlan(30000, 500, WarmupMode.UntilSteady);
        var failure = new Result<TimeSpan, string>.Failure("Inactivity timeout expired");
        var expectedOutcome = new Result<WarmupAmount, string>.Failure("Inactivity timeout expired");
        var expected = new BatchStep.Stopped(expectedOutcome);

        var step = WarmupBatcher.Decide(plan, BatchState.Empty, 500, failure);
        Assert.Equal(expected, step);
    }

    private static WarmupAmount Amount(BatchStep step) =>
        step.Match(run => throw new InvalidOperationException("Still running"), stopped => stopped.Outcome.OrThrow());

    // Each batch takes 10 % less time than the one before: the rate never settles.
    private static Result<TimeSpan, string> Faster(ref int batches)
    {
        batches++;
        var seconds = Math.Pow(0.9, batches);
        var took = TimeSpan.FromSeconds(seconds);
        return new Result<TimeSpan, string>.Success(took);
    }

    private static Result<TimeSpan, string> Recorded(List<int> sizes, int size)
    {
        sizes.Add(size);
        return new Result<TimeSpan, string>.Success(OneSecond);
    }
}
