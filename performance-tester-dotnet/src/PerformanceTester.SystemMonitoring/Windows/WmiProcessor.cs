using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// The first processor as WMI's <c>Win32_Processor</c> describes it, each property as text.
/// </summary>
/// <param name="Name">The model ("AMD Ryzen 9 7950X 16-Core Processor").</param>
/// <param name="NumberOfCores">Its physical cores.</param>
/// <param name="MaxClockSpeed">Its maximum speed in MHz.</param>
internal sealed record WmiProcessor(Option<string> Name, Option<string> NumberOfCores, Option<string> MaxClockSpeed);
