using System.Diagnostics;

namespace PerformanceTester.Setup.Launching;

/// <summary>
/// Waits for a started process to exit, and only for that. <see cref="Process.WaitForExitAsync"/> also waits until
/// its output is read to the end, which never comes while a child it left behind holds the same output open.
/// </summary>
internal static class ProcessExit
{
    /// <summary>Completes once <paramref name="process"/>, started with its exit events raised, has exited.</summary>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled first.</exception>
    public static Task WaitAsync(Process process, CancellationToken cancellationToken)
    {
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exited.TrySetResult();
        // It may have exited before the handler was added.
        if (process.HasExited)
        {
            exited.TrySetResult();
        }

        return exited.Task.WaitAsync(cancellationToken);
    }
}
