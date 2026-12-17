using Dunet;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Why a line of k6's JSON output gave no <see cref="K6Point"/>. Most lines are skipped on purpose: k6 writes a dozen
/// metrics per request and the load test uses four.
/// </summary>
[Union]
internal partial record ParseLineError
{
    /// <summary>The line is empty.</summary>
    partial record EmptyLine;

    /// <summary>The line isn't JSON.</summary>
    partial record InvalidJson(string Line);

    /// <summary>The line describes something other than a measurement, such as a metric's definition.</summary>
    partial record NotAPoint(string Type);

    /// <summary>The measurement is of a metric the load test doesn't use.</summary>
    partial record IrrelevantMetric(string Metric);

    /// <summary>The measurement has no time or no numeric value.</summary>
    partial record MalformedPoint(string Line);
}
