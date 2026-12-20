namespace PerformanceTester.Orchestration;

/// <summary>
/// The phases of a test run, in the order they run.
/// </summary>
public enum TestPhase
{
    /// <summary>Finds the service's process, starts the monitors, clears the database and the queues, connects the publisher.</summary>
    Setup,

    /// <summary>
    /// Publishes and consumes events, then calls both APIs, in batches until each rate is steady or reaches its limit (by
    /// default 30,000 events and 60,000 calls to each API), unmeasured; then clears the database and the queues again.
    /// </summary>
    Warmup,

    /// <summary>Publishes the events while the service consumes them, with every monitor running: the measured event test.</summary>
    EventTest,

    /// <summary>Loads the read API (<c>GET /kpi</c>) with k6: the measured API test.</summary>
    ApiTest,

    /// <summary>
    /// Clears the database, then loads the write API (<c>POST /instrument-status</c>) with k6: the measured write API
    /// test.
    /// </summary>
    WriteApiTest,

    /// <summary>Disconnects the publisher and stops the monitors, so their samples are complete.</summary>
    Teardown,

    /// <summary>Builds the report from the samples, and writes the JSON files and the chart.</summary>
    Reporting,
}
