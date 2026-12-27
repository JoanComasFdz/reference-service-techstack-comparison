using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class StoredWorkTests
{
    private static TestReport WithWriteErrors(TestReport report, int failed)
    {
        var write = report.Results.Phase4WriteApi!;
        var writeApi = write with { SuccessCount = write.TotalRequests - failed, ErrorCount = failed };
        var results = report.Results with { Phase4WriteApi = writeApi };
        return report with { Results = results };
    }

    public sealed class FindMismatches
    {
        [Theory]
        [InlineData(100)]
        [InlineData(null)]
        public void EveryEventIsStoredOrTheRowsWerentCounted_IsNone(int? stored)
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var report = Runs.WithEventsStored(go, stored);

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Empty(mismatches);
        }

        [Theory]
        [InlineData(99)]
        [InlineData(200)]
        public void TheRowsArentOnePerEvent_SaysSo(int stored)
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var report = Runs.WithEventsStored(go, stored);
            string[] expected = [$"{stored} rows stored for 100 events"];

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Equal(expected, mismatches);
        }

        [Theory]
        [InlineData(600)]
        [InlineData(605)]
        [InlineData(610)]
        public void TheWriteRowsLieBetweenTheSuccessfulWritesAndTheRequests_IsNone(int stored)
        {
            // 610 requests, 600 of them successful: a failed request may have stored its row.
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var written = Runs.WithWriteTest(go, requests: 610, rate: 300);
            var withErrors = WithWriteErrors(written, failed: 10);
            var report = Runs.WithWritesStored(withErrors, stored);

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Empty(mismatches);
        }

        [Theory]
        [InlineData(599)]
        [InlineData(611)]
        public void TheWriteRowsAreFewerThanTheSuccessfulWritesOrMoreThanTheRequests_SaysSo(int stored)
        {
            // k6 counts the request a worker has in flight when the duration ends, so a completed test has no row more.
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var written = Runs.WithWriteTest(go, requests: 610, rate: 300);
            var withErrors = WithWriteErrors(written, failed: 10);
            var report = Runs.WithWritesStored(withErrors, stored);
            string[] expected = [$"{stored} rows stored for 600 successful writes of 610 write requests"];

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Equal(expected, mismatches);
        }

        [Fact]
        public void AnAbortedWriteTestWithARowMorePerOtherWorker_IsNone()
        {
            // 4 workers: the abort cut off the requests the other 3 had in flight, which k6 didn't count.
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var written = Runs.WithWriteTest(go, requests: 610, rate: 300);
            var withErrors = WithWriteErrors(written, failed: 10);
            var aborted = Runs.WriteAborted(withErrors);
            var stored = Runs.WithWritesStored(aborted, 613);
            var configuration = stored.Configuration with { ApiConcurrentWorkers = 4 };
            var report = stored with { Configuration = configuration };

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Empty(mismatches);
        }

        [Fact]
        public void AnAbortedWriteTestWithMoreRowsThanTheOtherWorkersCouldAdd_SaysSo()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var written = Runs.WithWriteTest(go, requests: 610, rate: 300);
            var withErrors = WithWriteErrors(written, failed: 10);
            var aborted = Runs.WriteAborted(withErrors);
            var stored = Runs.WithWritesStored(aborted, 614);
            var configuration = stored.Configuration with { ApiConcurrentWorkers = 4 };
            var report = stored with { Configuration = configuration };
            string[] expected = ["614 rows stored for 600 successful writes of 610 write requests"];

            var mismatches = StoredWork.FindMismatches(report);
            Assert.Equal(expected, mismatches);
        }
    }
}
