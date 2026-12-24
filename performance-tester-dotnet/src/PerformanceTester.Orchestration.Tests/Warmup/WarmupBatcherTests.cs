using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.Warmup;

namespace PerformanceTester.Orchestration.Tests.Warmup;

public sealed class WarmupBatcherTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    // The batches compared separately: a list compares by reference in a record's equality.
    private static readonly IReadOnlyList<WarmupBatch> NoBatches = [];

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

    private static Result<TimeSpan, string> AnswerSteady(int size) => new Result<TimeSpan, string>.Success(OneSecond);

    private static BatchStep BuildStopped(int count, bool steady, TimeSpan took)
    {
        var amount = new WarmupAmount(count, steady, took, NoBatches);
        var outcome = new Result<WarmupAmount, string>.Success(amount);
        return new BatchStep.Stopped(outcome);
    }

    private static WarmupAmount ReadAmount(BatchStep step) =>
        step.Match(run => throw new InvalidOperationException("Still running"), stopped => stopped.Outcome.OrThrow());

    // Each batch takes 10 % less time than the one before: the rate never settles.
    private static Result<TimeSpan, string> AnswerFaster(ref int batches)
    {
        batches++;
        var seconds = Math.Pow(0.9, batches);
        var took = TimeSpan.FromSeconds(seconds);
        return new Result<TimeSpan, string>.Success(took);
    }

    private static Result<TimeSpan, string> RecordSize(List<int> sizes, int size)
    {
        sizes.Add(size);
        return new Result<TimeSpan, string>.Success(OneSecond);
    }

    // The step with its batches left out, to compare with Stopped.
    private static BatchStep DropBatches(BatchStep step) =>
        step.Match<BatchStep>(run => run, stopped => new BatchStep.Stopped(stopped.Outcome.Select(amount => amount with { Batches = NoBatches })));

    public sealed class Start
    {
        [Fact]
        public void TheLimitIsZero_StopsAtOnce()
        {
            var plan = new WarmupPlan(0, 500, WarmupMode.UntilSteady);
            var expected = BuildStopped(0, steady: false, TimeSpan.Zero);

            var step = WarmupBatcher.Start(plan);
            var stopped = DropBatches(step);
            Assert.Equal(expected, stopped);
        }
    }

    public sealed class Decide
    {
        [Fact]
        public void TheRateIsSteady_StopsAfterTwoWindows()
        {
            var plan = new WarmupPlan(30000, 500, WarmupMode.UntilSteady);
            var expected = BuildStopped(6000, steady: true, TimeSpan.FromSeconds(12));

            var step = RunToEnd(plan, AnswerSteady);
            var stopped = DropBatches(step);
            Assert.Equal(expected, stopped);
        }

        [Fact]
        public void Fixed_RunsToTheLimitEvenWhenSteady()
        {
            var plan = new WarmupPlan(10000, 500, WarmupMode.Fixed);
            var expected = BuildStopped(10000, steady: true, TimeSpan.FromSeconds(20));

            var step = RunToEnd(plan, AnswerSteady);
            var stopped = DropBatches(step);
            Assert.Equal(expected, stopped);
        }

        [Fact]
        public void TheRateKeepsImproving_StopsAtTheLimitNotSteady()
        {
            var plan = new WarmupPlan(10000, 500, WarmupMode.UntilSteady);
            var batches = 0;
            var expected = new WarmupAmount(10000, false, TimeSpan.Zero, NoBatches);

            var step = RunToEnd(plan, size => AnswerFaster(ref batches));
            var amount = ReadAmount(step);
            Assert.Equal(expected, amount with { Duration = TimeSpan.Zero, Batches = NoBatches });
        }

        [Fact]
        public void TheLimitIsNotAWholeNumberOfBatches_RunsASmallerLastBatch()
        {
            var plan = new WarmupPlan(1200, 500, WarmupMode.UntilSteady);
            var sizes = new List<int>();
            var expected = BuildStopped(1200, steady: false, TimeSpan.FromSeconds(3));
            IReadOnlyList<int> expectedSizes = [500, 500, 200];

            var step = RunToEnd(plan, size => RecordSize(sizes, size));
            var stopped = DropBatches(step);
            Assert.Equal(expected, stopped);
            Assert.Equal(expectedSizes, sizes);
        }

        [Fact]
        public void SeveralBatches_KeepsEachOldestFirst()
        {
            var plan = new WarmupPlan(1200, 500, WarmupMode.UntilSteady);
            var sizes = new List<int>();
            IReadOnlyList<WarmupBatch> expected = [new(500, OneSecond), new(500, OneSecond), new(200, OneSecond)];

            var step = RunToEnd(plan, size => RecordSize(sizes, size));
            var amount = ReadAmount(step);
            Assert.Equal(expected, amount.Batches);
        }

        [Fact]
        public void ABatchFails_StopsWithItsFailure()
        {
            var plan = new WarmupPlan(30000, 500, WarmupMode.UntilSteady);
            var failure = new Result<TimeSpan, string>.Failure("Inactivity timeout expired");
            var expectedOutcome = new Result<WarmupAmount, string>.Failure("Inactivity timeout expired");
            var expected = new BatchStep.Stopped(expectedOutcome);

            var step = WarmupBatcher.Decide(plan, BatchState.Empty, 500, failure);
            Assert.Equal(expected, step);
        }
    }
}
