using System.Globalization;

namespace PerformanceTester.Setup.Launching;

/// <summary>
/// The processes a service started, read from Linux's <c>/proc</c>: stopping a service stops them too, so none is left
/// running (and holding its output open) once the service has stopped.
/// </summary>
internal static class ProcessTree
{
    /// <summary>
    /// The children of <paramref name="processId"/>, their children, and so on; none where there is no <c>/proc</c>
    /// or the processes ended while they were read.
    /// </summary>
    public static IReadOnlyList<int> FindDescendants(int processId)
    {
        var children = FindChildren(processId);
        return children
            .SelectMany(child => FindDescendants(child).Prepend(child))
            .ToList();
    }

    private static IReadOnlyList<int> FindChildren(int processId)
    {
        var id = processId.ToString(CultureInfo.InvariantCulture);
        var tasks = Path.Combine("/proc", id, "task");
        try
        {
            return Directory.EnumerateDirectories(tasks)
                .Select(task => Path.Combine(task, "children"))
                .Select(File.ReadAllText)
                .SelectMany(text => text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(id => int.Parse(id, CultureInfo.InvariantCulture))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It ended while it was read, or there is no /proc: no children to stop.
            return [];
        }
    }
}
