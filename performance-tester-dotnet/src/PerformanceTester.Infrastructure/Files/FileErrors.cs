namespace PerformanceTester.Infrastructure.Files;

/// <summary>
/// The exceptions a file or folder operation throws for reasons outside the program: the path isn't there, isn't
/// readable or writable, or the disk failed. They are expected outcomes, turned into failures where the file is
/// touched; any other exception is a bug and propagates.
/// </summary>
public static class FileErrors
{
    /// <summary>Whether <paramref name="exception"/> is an expected file or folder error.</summary>
    /// <param name="exception">The exception a file or folder operation threw.</param>
    /// <returns>True for <see cref="IOException"/> (and its subclasses) and <see cref="UnauthorizedAccessException"/>.</returns>
    public static bool IsExpected(Exception exception)
    {
        return exception is IOException or UnauthorizedAccessException;
    }
}
