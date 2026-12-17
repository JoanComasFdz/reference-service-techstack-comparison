namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// What <see cref="PlatformDetection.Detect"/> found: where to read the metrics, and whether the tester runs in WSL2.
/// </summary>
internal sealed record DetectedPlatform(SystemSource Source, bool IsWsl2);
