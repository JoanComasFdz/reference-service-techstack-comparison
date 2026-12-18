namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// Builder for throughput samples with statistical properties.
/// </summary>
internal static class ThroughputMetricSampleBuilder
{
    public static IReadOnlyList<ThroughputMetricSample> Create(
        DateTime baseTime,
        double targetAverage,
        double targetCv)
    {
        var random = new Random(42);
        var rawValues = new List<double>();
        var variance = targetAverage * (targetCv / 100.0);

        for (int i = 0; i < 10; i++)
        {
            var value = targetAverage + ((random.NextDouble() - 0.5) * 2 * variance);
            var nonNegativeValue = Math.Max(0, value);
            rawValues.Add(nonNegativeValue);
        }

        var currentAvg = rawValues.Average();
        var adjustment = targetAverage - currentAvg;

        var samples = new List<ThroughputMetricSample>();
        for (int i = 0; i < rawValues.Count; i++)
        {
            var sample = new ThroughputMetricSample
            {
                Timestamp = baseTime.AddSeconds(i * 0.1),
                ElapsedSeconds = i * 0.1,
                Rate = Math.Max(0, rawValues[i] + adjustment),
                CumulativeCount = (i + 1) * 100
            };
            samples.Add(sample);
        }

        return samples;
    }

    /// <summary>
    /// Creates simple throughput samples with linear progression for deterministic testing.
    /// </summary>
    public static IReadOnlyList<ThroughputMetricSample> CreateSimple(
        DateTime baseTime,
        int count,
        double startRate = 100.0,
        double rateIncrement = 10.0)
    {
        var samples = new List<ThroughputMetricSample>();
        for (int i = 0; i < count; i++)
        {
            var sample = new ThroughputMetricSample
            {
                Timestamp = baseTime.AddSeconds(i * 0.1),
                ElapsedSeconds = i * 0.1,
                Rate = startRate + (i * rateIncrement),
                CumulativeCount = (i + 1) * 10
            };
            samples.Add(sample);
        }
        return samples;
    }

    /// <summary>
    /// Creates throughput samples with known statistics for testing calculations.
    /// Average: 100.00, Peak: 150.00, Min: 50.00
    /// </summary>
    public static IReadOnlyList<ThroughputMetricSample> CreateWithKnownStatistics(DateTime baseTime)
    {
        return new List<ThroughputMetricSample>
        {
            new() { Timestamp = baseTime, ElapsedSeconds = 0.1, Rate = 100.0, CumulativeCount = 10 },
            new() { Timestamp = baseTime.AddSeconds(0.1), ElapsedSeconds = 0.2, Rate = 150.0, CumulativeCount = 25 },
            new() { Timestamp = baseTime.AddSeconds(0.2), ElapsedSeconds = 0.3, Rate = 75.0, CumulativeCount = 32 },
            new() { Timestamp = baseTime.AddSeconds(0.3), ElapsedSeconds = 0.4, Rate = 50.0, CumulativeCount = 37 },
            new() { Timestamp = baseTime.AddSeconds(0.4), ElapsedSeconds = 0.5, Rate = 125.0, CumulativeCount = 50 }
        };
    }

    /// <summary>
    /// Creates throughput samples with zeros interspersed for testing min calculation.
    /// Min should exclude zeros and return 50.0
    /// </summary>
    public static IReadOnlyList<ThroughputMetricSample> CreateWithZeros(DateTime baseTime)
    {
        return new List<ThroughputMetricSample>
        {
            new() { Timestamp = baseTime, ElapsedSeconds = 0.1, Rate = 100.0, CumulativeCount = 10 },
            new() { Timestamp = baseTime.AddSeconds(0.1), ElapsedSeconds = 0.2, Rate = 150.0, CumulativeCount = 25 },
            new() { Timestamp = baseTime.AddSeconds(0.2), ElapsedSeconds = 0.3, Rate = 0.0, CumulativeCount = 25 },
            new() { Timestamp = baseTime.AddSeconds(0.3), ElapsedSeconds = 0.4, Rate = 75.0, CumulativeCount = 32 },
            new() { Timestamp = baseTime.AddSeconds(0.4), ElapsedSeconds = 0.5, Rate = 0.0, CumulativeCount = 32 },
            new() { Timestamp = baseTime.AddSeconds(0.5), ElapsedSeconds = 0.6, Rate = 50.0, CumulativeCount = 37 }
        };
    }
}
