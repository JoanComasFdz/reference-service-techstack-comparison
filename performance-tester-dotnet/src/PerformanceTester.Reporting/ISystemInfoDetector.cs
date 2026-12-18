namespace PerformanceTester.Reporting;

/// <summary>
/// Detects the machine a test runs on: its operating system, CPU, RAM and disks, which the report describes. One
/// implementation per platform (Linux, including WSL; macOS; Windows), chosen once by <c>AddReporting</c>.
/// </summary>
public interface ISystemInfoDetector
{
    /// <summary>
    /// The machine. Detected once, at the first call, and shared by every later call: the machine doesn't change
    /// during a run, and detecting it runs commands that take seconds. So it can't be cancelled.
    /// </summary>
    /// <returns>
    /// Always a description: a part that can't be detected (a file that can't be read, a command that isn't installed
    /// or fails) is logged and described as unknown, as <see cref="Hardware.Undetected"/> says, and the report is still
    /// written.
    /// </returns>
    Task<SystemInfo> GetSystemInfoAsync();
}
