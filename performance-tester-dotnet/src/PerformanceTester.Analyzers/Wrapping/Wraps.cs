using System.Collections.Generic;
using System.Linq;

namespace PerformanceTester.Analyzers.Wrapping;

/// <summary>
/// Pure decisions of PT0003, on line numbers only.
/// </summary>
internal static class Wraps
{
    /// <summary>
    /// Whether a list whose items start on <paramref name="itemLines"/>, opened on <paramref name="openLine"/>,
    /// is wrapped all or nothing: every item on the opening line, or every item on a line of its own.
    /// </summary>
    public static bool IsAllOrNothing(IReadOnlyList<int> itemLines, int openLine)
    {
        if (itemLines.Count < 2)
        {
            return true;
        }

        var allOnTheOpeningLine = itemLines.All(line => line == openLine);
        var onePerLine = itemLines.Distinct().Count() == itemLines.Count;
        return allOnTheOpeningLine || onePerLine;
    }
}
