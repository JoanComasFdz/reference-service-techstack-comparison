namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// Builder for resource usage samples.
/// </summary>
internal static class ResourceSampleBuilder
{
    public static IReadOnlyList<ProcessResourceSample> CreateProcess(
        DateTime baseTime,
        double targetAvgCpu,
        double targetAvgMemory)
    {
        var rawCpuValues = new List<double>();
        var rawMemoryValues = new List<double>();

        for (int i = 0; i < 10; i++)
        {
            var cpuVariance = (i % 3 - 1) * 2.0;
            var memoryVariance = (i % 3 - 1) * 10.0;

            rawCpuValues.Add(targetAvgCpu + cpuVariance);
            rawMemoryValues.Add(targetAvgMemory + memoryVariance);
        }

        var cpuAdjustment = targetAvgCpu - rawCpuValues.Average();
        var memoryAdjustment = targetAvgMemory - rawMemoryValues.Average();

        var samples = new List<ProcessResourceSample>();
        for (int i = 0; i < rawCpuValues.Count; i++)
        {
            var sample = new ProcessResourceSample
            {
                Timestamp = baseTime.AddSeconds(i * 0.5),
                ElapsedSeconds = i * 0.5,
                CpuPercent = rawCpuValues[i] + cpuAdjustment,
                MemoryRssMb = rawMemoryValues[i] + memoryAdjustment,
                Threads = 5 + i
            };
            samples.Add(sample);
        }

        return samples;
    }

    /// <summary>
    /// Creates simple process resource samples with linear progression for deterministic testing.
    /// </summary>
    public static IReadOnlyList<ProcessResourceSample> CreateProcessSimple(
        DateTime baseTime,
        int count,
        double startCpu = 25.0,
        double cpuIncrement = 2.0,
        double startMemory = 100.0,
        double memoryIncrement = 5.0)
    {
        var samples = new List<ProcessResourceSample>();
        for (int i = 0; i < count; i++)
        {
            var sample = new ProcessResourceSample
            {
                Timestamp = baseTime.AddSeconds(i * 0.5),
                ElapsedSeconds = i * 0.5,
                CpuPercent = startCpu + (i * cpuIncrement),
                MemoryRssMb = startMemory + (i * memoryIncrement),
                Threads = 5 + i
            };
            samples.Add(sample);
        }

        return samples;
    }

    public static IReadOnlyList<ContainerResourceSample> CreateContainer(DateTime baseTime, int count)
    {
        var samples = new List<ContainerResourceSample>();

        for (int i = 0; i < count; i++)
        {
            var sample = new ContainerResourceSample
            {
                Timestamp = baseTime.AddSeconds(i * 3.0),
                ElapsedSeconds = i * 3.0,
                CpuPercent = 15.0 + (i * 1.0),
                MemoryMb = 200.0 + (i * 10.0)
            };
            samples.Add(sample);
        }

        return samples;
    }

    /// <summary>
    /// Creates system-wide resource samples with memory breakdown (used, total, percent).
    /// </summary>
    public static IReadOnlyList<SystemResourceSample> CreateSystem(
        DateTime baseTime,
        int count,
        double totalMemoryMb = 16000.0)
    {
        var samples = new List<SystemResourceSample>();

        for (int i = 0; i < count; i++)
        {
            var memoryUsedMb = 3500.0 + (i * 20.0);
            var sample = new SystemResourceSample
            {
                Timestamp = baseTime.AddSeconds(i * 0.5),
                ElapsedSeconds = i * 0.5,
                CpuPercent = 10.0 + (i * 2.0),
                MemoryUsedMb = memoryUsedMb,
                MemoryTotalMb = totalMemoryMb,
                MemoryPercent = Math.Round((memoryUsedMb / totalMemoryMb) * 100.0, 2)
            };
            samples.Add(sample);
        }

        return samples;
    }

    /// <summary>
    /// Creates simple container resource samples with linear progression for deterministic testing.
    /// </summary>
    public static IReadOnlyList<ContainerResourceSample> CreateContainerSimple(
        DateTime baseTime,
        int count,
        double startCpu = 15.0,
        double cpuIncrement = 1.0,
        double startMemory = 200.0,
        double memoryIncrement = 10.0)
    {
        var samples = new List<ContainerResourceSample>();
        for (int i = 0; i < count; i++)
        {
            var sample = new ContainerResourceSample
            {
                Timestamp = baseTime.AddSeconds(i * 3.0),
                ElapsedSeconds = i * 3.0,
                CpuPercent = startCpu + (i * cpuIncrement),
                MemoryMb = startMemory + (i * memoryIncrement)
            };
            samples.Add(sample);
        }

        return samples;
    }
}
