using System;
using System.Collections.Generic;
using System.Linq;

namespace PerformanceTester.Functional;

/// <summary>
/// Sequences of <see cref="Option{T}"/>: keeps the values there are.
/// </summary>
public static class OptionEnumerableExtensions
{
    /// <summary>
    /// The values <paramref name="choose"/> gives for <paramref name="source"/>, in order, leaving out each <c>None</c>.
    /// <code>
    /// var measured = runs.Choose(run => run.PeakMemory);
    /// </code>
    /// </summary>
    public static IEnumerable<U> Choose<T, U>(this IEnumerable<T> source, Func<T, Option<U>> choose) =>
        source
            .Select(choose)
            .OfType<Option<U>.Some>()
            .Select(some => some.Value);
}
