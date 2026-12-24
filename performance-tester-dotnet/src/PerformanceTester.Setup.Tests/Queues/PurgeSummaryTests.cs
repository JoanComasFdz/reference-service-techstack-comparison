using PerformanceTester.Functional;
using PerformanceTester.Setup.Queues;

namespace PerformanceTester.Setup.Tests.Queues;

public sealed class PurgeSummaryTests
{
    private static QueuePurge Purged(string queue)
    {
        var none = new Option<string>.None();
        return new QueuePurge(queue, none);
    }

    private static QueuePurge NotPurged(string queue, string error)
    {
        var some = new Option<string>.Some(error);
        return new QueuePurge(queue, some);
    }

    [Fact]
    public void Of_WhenEveryQueueWasPurged_ShouldSucceed()
    {
        QueuePurge[] purges = [Purged("go"), Purged("rust")];
        var summary = PurgeSummary.Summarize(purges);
        Assert.IsType<Result<Unit, string>.Success>(summary);
    }

    [Fact]
    public void Of_WhenThereWereNoQueues_ShouldSucceed()
    {
        var summary = PurgeSummary.Summarize([]);
        Assert.IsType<Result<Unit, string>.Success>(summary);
    }

    [Fact]
    public void Of_WhenSomeQueuesFailed_ShouldNameEachWithItsReason()
    {
        QueuePurge[] purges = [Purged("go"), NotPurged("rust", "404 Not Found"), NotPurged("bun", "timed out")];
        var summary = PurgeSummary.Summarize(purges);
        var failure = Assert.IsType<Result<Unit, string>.Failure>(summary);
        Assert.Equal("Failed to purge 2 of 3 queues: rust (404 Not Found), bun (timed out)", failure.Error);
    }
}
