using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// Reads what <c>ConvertTo-Json</c> prints: an array of objects, or a single object when the query found only one
/// (one disk, one memory module).
/// </summary>
internal static class PowerShellJson
{
    /// <summary>
    /// Each object of <paramref name="output"/>, read by <paramref name="read"/>. Fails when the output isn't JSON, or
    /// holds no object.
    /// </summary>
    /// <param name="output">What the query printed.</param>
    /// <param name="what">What the objects are, for the failure ("disk").</param>
    /// <param name="read">Reads one object; its values are gone once this returns.</param>
    public static Result<IReadOnlyList<T>, string> ParseObjects<T>(string output, string what, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(output);
            var root = document.RootElement;
            IReadOnlyList<T> objects = root.ValueKind switch
            {
                JsonValueKind.Array => root.EnumerateArray().Where(IsObject).Select(read).ToList(),
                JsonValueKind.Object => [read(root)],
                _ => [],
            };
            return objects.Count > 0
                ? new Result<IReadOnlyList<T>, string>.Success(objects)
                : new Result<IReadOnlyList<T>, string>.Failure($"The query printed no {what}: '{output.Trim()}'");
        }
        catch (JsonException ex)
        {
            return new Result<IReadOnlyList<T>, string>.Failure($"The query didn't print JSON ({ex.Message}): '{output.Trim()}'");
        }
    }

    /// <summary>The text of <paramref name="name"/>; none when it is missing or null. A number is its digits.</summary>
    public static Option<string> ReadText(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? ToSomeText(value)
            : new Option<string>.None();
    }

    /// <summary>The whole number <paramref name="name"/>; 0 when it is missing, null or not a whole number.</summary>
    public static long ReadNumber(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : 0;
    }

    private static Option<string> ToSomeText(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
        return new Option<string>.Some(text);
    }

    private static bool IsObject(JsonElement element) => element.ValueKind == JsonValueKind.Object;
}
