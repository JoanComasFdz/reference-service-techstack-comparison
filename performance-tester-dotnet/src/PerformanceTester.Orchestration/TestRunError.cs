namespace PerformanceTester.Orchestration;

/// <summary>
/// Why a test run failed: the phase it failed in, and the reason.
/// </summary>
public sealed record TestRunError(TestPhase Phase, string Message);
