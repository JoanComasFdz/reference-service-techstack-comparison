using Dunet;
using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting.Reading;

/// <summary>
/// An effect <see cref="OutputReader.Decide"/> asks the shell to carry out. Describes the effect; does not perform it.
/// </summary>
[Union]
internal partial record ReadingAction
{
    /// <summary>Keep <paramref name="Point"/> for the summary.</summary>
    partial record KeepPoint(K6Point Point);

    /// <summary>Send <paramref name="Progress"/> to the caller's progress callback.</summary>
    partial record Report(ApiLoadTesterProgress Progress);

    /// <summary>Log <paramref name="Line"/>, which looked like a measurement but couldn't be read.</summary>
    partial record LogUnreadable(string Line);
}
