using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

/// <summary>
/// The path of a file the slice wrote (the comparison, the chart), as the folder it was given and the file's name.
/// </summary>
public sealed record FilePath
{
    private FilePath(string value) => Value = value;

    /// <summary>The path, relative when the folder was.</summary>
    public string Value { get; }

    /// <summary><paramref name="path"/> as a file's path; a failure when it is empty or holds a character no path can.</summary>
    public static Result<FilePath, string> Parse(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return new Result<FilePath, string>.Failure("A file's path can't be empty");
        }

        var invalidCharacters = Path.GetInvalidPathChars();
        if (path.IndexOfAny(invalidCharacters) >= 0)
        {
            return new Result<FilePath, string>.Failure($"Not a valid file path: \"{path}\"");
        }

        var filePath = new FilePath(path);
        return new Result<FilePath, string>.Success(filePath);
    }

    public override string ToString() => Value;
}
