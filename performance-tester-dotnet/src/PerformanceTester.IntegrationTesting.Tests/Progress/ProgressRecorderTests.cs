using PerformanceTester.IntegrationTesting.Progress;

namespace PerformanceTester.IntegrationTesting.Tests.Progress;

public sealed class ProgressRecorderTests
{
    [Fact]
    public async Task WaitUntilAsync_WhenAlreadyReported_ShouldReturnWithoutWaiting()
    {
        int[] bothReports = [1, 2];
        var recorder = new ProgressRecorder<int>();
        recorder.Report(1);
        recorder.Report(2);

        var timeout = TimeSpan.FromMilliseconds(50);
        await recorder.WaitUntilAsync(received => received.Count == 2, timeout);

        Assert.Equal(bothReports, recorder.Received);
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

        var timeout = TimeSpan.FromSeconds(5);
        await recorder.WaitUntilAsync(received => received.Contains(3), timeout);
        await reporter;

        int[] allFive = [1, 2, 3, 4, 5];
        Assert.Equal(allFive, recorder.Received);
    }

    [Fact]
    public async Task WaitUntilAsync_WhenTheConditionNeverHolds_ShouldThrowTimeoutListingWhatWasReceived()
    {
        var recorder = new ProgressRecorder<string>();
        recorder.Report("started");

        var timeout = TimeSpan.FromMilliseconds(100);
        var exception = await Assert.ThrowsAsync<TimeoutException>(
            () => recorder.WaitUntilAsync(received => received.Contains("done"), timeout));
        Assert.Contains("[started]", exception.Message);
    }

    [Fact]
    public async Task Report_FromManyThreadsAtOnce_ShouldKeepEveryReport()
    {
        var recorder = new ProgressRecorder<int>();

        var reporters = Enumerable.Range(0, 8).Select(thread => Task.Run(() =>
        {
            foreach (var value in Enumerable.Range(thread * 1000, 1000))
            {
                recorder.Report(value);
            }
        }));

        await Task.WhenAll(reporters);

        var expected = Enumerable.Range(0, 8000);
        var received = recorder.Received.Order();
        Assert.Equal(expected, received);
    }
}
