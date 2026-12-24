using PerformanceTester.Functional;
using PerformanceTester.Setup.Queues;

namespace PerformanceTester.Setup.Tests.Queues;

public sealed class PurgeSummaryTests
{
    private static QueuePurge BuildPurged(string queue)
    {
        var none = new Option<string>.None();
        return new QueuePurge(queue, none);
    }

    private static QueuePurge BuildNotPurged(string queue, string error)
    {
        var some = new Option<string>.Some(error);
        return new QueuePurge(queue, some);
    }

    public sealed class Summarize
    {
        [Fact]
        public void EveryQueuePurged_Succeeds()
        {
            QueuePurge[] purges = [BuildPurged("go"), BuildPurged("rust")];
            var summary = PurgeSummary.Summarize(purges);
            Assert.IsType<Result<Unit, string>.Success>(summary);
        }

        [Fact]
        public void NoQueues_Succeeds()
        {
            var summary = PurgeSummary.Summarize([]);
            Assert.IsType<Result<Unit, string>.Success>(summary);
        }

        [Fact]
        public void SomeQueuesFailed_NamesEachWithItsReason()
        {
            QueuePurge[] purges = [BuildPurged("go"), BuildNotPurged("rust", "404 Not Found"), BuildNotPurged("bun", "timed out")];
            var summary = PurgeSummary.Summarize(purges);
            var failure = Assert.IsType<Result<Unit, string>.Failure>(summary);
            Assert.Equal("Failed to purge 2 of 3 queues: rust (404 Not Found), bun (timed out)", failure.Error);
        }
    }
}
