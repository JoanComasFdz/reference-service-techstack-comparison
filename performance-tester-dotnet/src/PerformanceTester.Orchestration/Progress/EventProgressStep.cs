using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Progress;

/// <summary>
/// What <see cref="RunProgress.FromEvents"/> returns: when progress was last reported, and what to report now, if
/// anything.
/// </summary>
internal sealed record EventProgressStep(DateTimeOffset LastReport, Option<TestRunProgress> Report);
