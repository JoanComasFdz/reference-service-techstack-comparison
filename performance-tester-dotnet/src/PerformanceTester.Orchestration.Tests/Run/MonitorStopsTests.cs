using PerformanceTester.DockerMonitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Tests.Run;

public sealed class MonitorStopsTests
{
    private static readonly ProcessId Pid = ProcessId.Parse(42).OrThrow();

    private static readonly ContainerName RabbitMq = ContainerName.Parse("performancetest-rabbitmq").OrThrow();

    public sealed class Report
    {
        [Fact]
        public void EveryMonitorStoppedAtTheEnd_LeavesNoReason()
        {
            var stops = new MonitorStops();
            var processStopped = new ProcessMonitorProgress.MonitoringStopped(Pid, SampleCount.Zero);
            var systemStopped = new SystemMonitorProgress.MonitoringStopped(SampleCount.Zero);
            var dockerCompleted = new DockerMonitorProgress.MonitoringCompleted(RabbitMq, SampleCount.Zero);

            stops.Report(processStopped);
            stops.Report(systemStopped);
            stops.Report(dockerCompleted);
            Assert.IsType<Option<string>.None>(stops.Service);
            Assert.IsType<Option<string>.None>(stops.System);
            var rabbitMqStop = stops.FindContainerStop(RabbitMq.Value);
            Assert.IsType<Option<string>.None>(rabbitMqStop);
        }

        [Fact]
        public void TheProcessExited_IsTheServicesReasonAndTheFirstIsKept()
        {
            var stops = new MonitorStops();
            var exited = new ProcessMonitorProgress.ProcessExited(Pid, SampleCount.Zero);
            var notFound = new ProcessMonitorProgress.ProcessNotFound(Pid);

            stops.Report(exited);
            stops.Report(notFound);
            var reason = Assert.IsType<Option<string>.Some>(stops.Service);
            Assert.Equal("the process exited", reason.Value);
        }

        [Fact]
        public void TheSystemCouldntBeRead_IsTheSystemsReason()
        {
            var stops = new MonitorStops();
            var failed = new SystemMonitorProgress.Failed("/proc/stat is gone");

            stops.Report(failed);
            var reason = Assert.IsType<Option<string>.Some>(stops.System);
            Assert.Equal("the system couldn't be read: /proc/stat is gone", reason.Value);
        }

        [Fact]
        public void ADockerMonitorGaveUp_IsThatContainersReasonOnly()
        {
            var stops = new MonitorStops();
            var failed = new DockerMonitorProgress.Failed(RabbitMq, "10 attempts failed");

            stops.Report(failed);
            var rabbitMqStop = stops.FindContainerStop(RabbitMq.Value);
            var postgresStop = stops.FindContainerStop("performancetest-postgres");
            var reason = Assert.IsType<Option<string>.Some>(rabbitMqStop);
            Assert.Equal("Docker monitoring gave up: 10 attempts failed", reason.Value);
            Assert.IsType<Option<string>.None>(postgresStop);
        }
    }
}
