namespace PerformanceTester.Reporting.IntegrationTests.ContractTests;

/// <summary>
/// Timestamp format patterns for contract verification.
/// </summary>
public enum TimestampFormat
{
    /// <summary>
    /// Main report format: "YYYY-MM-DD HH:MM:SS"
    /// </summary>
    TestDate,

    /// <summary>
    /// Sample timestamp: "YYYY-MM-DDTHH:MM:SS.ffffff" (no timezone)
    /// </summary>
    Iso8601WithMicroseconds,

    /// <summary>
    /// Sample timestamp with timezone: "YYYY-MM-DDTHH:MM:SS.ffffff+00:00"
    /// </summary>
    Iso8601WithTimezone
}
