using System.Threading.Channels;
using PerformanceTester.DockerMonitoring.Stats;

namespace PerformanceTester.DockerMonitoring.Tests.Stats;

public sealed class SynchronousProgressTests
{
    public sealed class Report
    {
        [Fact]
        public async Task SeveralValues_WritesEachInOrderBeforeReturning()
        {
            var channel = Channel.CreateUnbounded<int>();
            IProgress<int> progress = new SynchronousProgress<int>(value => channel.Writer.TryWrite(value));
            var reported = Enumerable.Range(0, 10_000).ToList();

            foreach (var value in reported)
            {
                progress.Report(value);
            }

            // Completing right after the last report, as the stats stream does when Docker closes it, loses nothing.
            channel.Writer.Complete();
            var received = await channel.Reader.ReadAllAsync().ToListAsync();
            Assert.Equal(reported, received);
        }
    }
}
