using MathNet.Numerics.Statistics;
using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Summaries;

/// <summary>
/// The statistics of a report's series: sample standard deviation (N-1), CV% = stdDev / mean * 100, a min that
/// excludes zeros, and a mode over values rounded to integers.
/// </summary>
internal static class SampleStatistics
{
    /// <summary>
    /// Calculates average (mean) of values.
    /// Returns NaN if collection is empty: nothing was measured, which is not the same as 0, and must not win a
    /// "lower is better" medal (the comparison skips NaN).
    /// </summary>
    public static double CalculateAverage(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return double.NaN;
        }

        return valuesList.Average();
    }

    /// <summary>
    /// Calculates sample standard deviation (N-1 denominator).
    /// Returns 0.0 if fewer than 2 values.
    /// </summary>
    public static double CalculateStandardDeviation(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count < 2)
        {
            return 0.0;
        }

        return Statistics.StandardDeviation(valuesList);
    }

    /// <summary>
    /// Calculates coefficient of variation as percentage.
    /// Formula: (standardDeviation / mean) * 100.
    /// Returns 0.0 if mean is zero (division by zero).
    /// </summary>
    /// <remarks>
    /// Lower CV% indicates more stable, consistent performance.
    /// Typical interpretation:
    /// - CV% &lt; 10%: Low variability (very stable)
    /// - CV% 10-20%: Moderate variability
    /// - CV% &gt; 20%: High variability (unstable)
    /// </remarks>
    public static double CalculateCoefficientOfVariation(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count < 2)
        {
            return 0.0;
        }

        var mean = valuesList.Average();
        if (mean == 0.0)
        {
            return 0.0;
        }

        var stdDev = Statistics.StandardDeviation(valuesList);
        return (stdDev / mean) * 100.0;
    }

    /// <summary>
    /// Calculates mode (most frequently occurring value).
    /// Values are rounded to nearest integer before frequency analysis.
    /// Returns 0 if collection is empty. A tie goes to the higher value.
    /// </summary>
    public static int CalculateMode(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return 0;
        }

        // Round to nearest integer and count frequency
        var frequencies = valuesList
            .Select(v => (int)Math.Round(v))
            .GroupBy(v => v)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key) // Tie-breaker: prefer higher value
            .FirstOrDefault();

        return frequencies?.Key ?? 0;
    }

    /// <summary>
    /// Calculates minimum value, excluding zeros.
    /// Returns 0.0 if no non-zero values exist. The average includes the zeros.
    /// </summary>
    public static double CalculateMinExcludingZeros(IEnumerable<double> values)
    {
        var nonZeroValues = values.Where(v => v > 0).ToList();
        if (nonZeroValues.Count == 0)
        {
            return 0.0;
        }

        return nonZeroValues.Min();
    }

    /// <summary>
    /// Calculates maximum value.
    /// Returns NaN if collection is empty (nothing was measured; see <see cref="CalculateAverage"/>).
    /// </summary>
    public static double CalculateMax(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return double.NaN;
        }

        return valuesList.Max();
    }

    /// <summary>
    /// The mean time per event or call in milliseconds, 1000.0 / averageRate (1000 events/s is 1.0 ms).
    /// Not a measured response time. Returns 0.0 if average rate is zero.
    /// </summary>
    public static double CalculateAverageResponseTime(double averageRate)
    {
        if (averageRate == 0.0)
        {
            return 0.0;
        }

        return 1000.0 / averageRate;
    }

    /// <summary>
    /// The summary of a throughput series, oldest first, around <paramref name="averageRate"/>, the average the test
    /// measured for it (<see cref="Throughputs"/>).
    /// </summary>
    /// <remarks>
    /// The average is not computed again from the samples: a second definition would rank a number that isn't the one
    /// in the run's report. Peak, min (zeros excluded), standard deviation and CV% describe the windows' rates; the
    /// mean time per event or call is 1000 / average. Without a sample, only the average is set.
    /// </remarks>
    public static ThroughputSummary CalculateThroughputSummary(IReadOnlyList<ThroughputMetricSample> samples, double averageRate)
    {
        var avgRate = Math.Round(averageRate, 2);
        var avgResponseTime = CalculateAverageResponseTime(averageRate);
        var avgResponseTimeMs = Math.Round(avgResponseTime, 3);
        if (samples.Count == 0)
        {
            return new ThroughputSummary
            {
                AvgRate = avgRate,
                PeakRate = 0.0,
                MinRate = 0.0,
                StdDevRate = 0.0,
                CvRate = 0.0,
                AvgResponseTimeMs = avgResponseTimeMs,
                TotalSamples = 0,
                TotalCount = 0
            };
        }

        var rates = samples.Select(sample => sample.Rate).ToList();
        var peakRate = CalculateMax(rates);
        var minRate = CalculateMinExcludingZeros(rates); // Excludes zeros
        var stdDevRate = CalculateStandardDeviation(rates);
        var cvRate = CalculateCoefficientOfVariation(rates);
        var totalCount = samples[^1].CumulativeCount;

        return new ThroughputSummary
        {
            AvgRate = avgRate,
            PeakRate = Math.Round(peakRate, 2),
            MinRate = Math.Round(minRate, 2),
            StdDevRate = Math.Round(stdDevRate, 2),
            CvRate = Math.Round(cvRate, 1), // 1 decimal place for CV%
            AvgResponseTimeMs = avgResponseTimeMs,
            TotalSamples = samples.Count,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Calculates resource summary statistics (CPU or memory).
    /// </summary>
    /// <param name="values">Resource metric values.</param>
    /// <param name="unit">Unit of measurement (e.g., "%", "MiB").</param>
    /// <returns>Resource summary with statistical metrics.</returns>
    public static ResourceSummary CalculateResourceSummary(IEnumerable<double> values, string unit)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return new ResourceSummary
            {
                Avg = 0.0,
                Min = 0.0,
                Max = 0.0,
                Mode = 0,
                Unit = unit
            };
        }

        var avg = CalculateAverage(valuesList);
        var min = valuesList.Min();
        var max = valuesList.Max();
        var mode = CalculateMode(valuesList);

        return new ResourceSummary
        {
            Avg = Math.Round(avg, 2),
            Min = Math.Round(min, 2),
            Max = Math.Round(max, 2),
            Mode = mode,
            Unit = unit
        };
    }
}
