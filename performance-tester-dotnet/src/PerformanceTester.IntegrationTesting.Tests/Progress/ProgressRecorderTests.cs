using PerformanceTester.IntegrationTesting.Progress;

namespace PerformanceTester.IntegrationTesting.Tests.Progress;

public sealed class ProgressRecorderTests
{
    [Fact]
    public async Task WaitUntilAsync_WhenAlreadyReported_ShouldReturnWithoutWaiting()
    {
        var recorder = new ProgressRecorder<int>();
        recorder.Report(1);
        recorder.Report(2);

        await recorder.WaitUntilAsync(received => received.Count == 2, TimeSpan.FromMilliseconds(50));

        Assert.Equal([1, 2], recorder.Received);
    }

    [Fact]
    public async Task WaitUntilAsync_WhenReportedLaterFromAnotherThread_ShouldReturnOnceTheConditionHolds()
    {
        var recorder = new ProgressRecorder<int>();

        var reporter = Task.Run(async () =>
        {
            foreach (var value in Enumerable.Range(1, 5))
            {
                await Task.Delay(10);
                recorder.Report(value);
            }
        });

        await recorder.WaitUntilAsync(received => received.Contains(3), TimeSpan.FromSeconds(5));
        await reporter;

        Assert.Equal([1, 2, 3, 4, 5], recorder.Received);
    }

    [Fact]
    public async Task WaitUntilAsync_WhenTheConditionNeverHolds_ShouldThrowTimeoutListingWhatWasReceived()
    {
        var recorder = new ProgressRecorder<string>();
        recorder.Report("started");

        var exception = await Assert.ThrowsAsync<TimeoutException>(
            () => recorder.WaitUntilAsync(received => received.Contains("done"), TimeSpan.FromMilliseconds(100)));

        Assert.Contains("[started]", exception.Message);
    }

    [Fact]
    public async Task Report_FromManyThreadsAtOnce_ShouldKeepEveryReport()
    {
        var recorder = new ProgressRecorder<int>();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(() =>
        {
            foreach (var value in Enumerable.Range(thread * 1000, 1000))
            {
                recorder.Report(value);
            }
        })));

        Assert.Equal(Enumerable.Range(0, 8000), recorder.Received.Order());
    }
}
