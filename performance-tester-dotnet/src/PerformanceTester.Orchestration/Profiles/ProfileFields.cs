using System.Text.Json;
using PerformanceTester.Functional;
using Errors = System.Collections.Generic.IReadOnlyList<string>;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Reading a profile's fields: each check adds where it is (<c>service.start.command</c>) to its mistake, so every
/// mistake in a profile can be listed at once. Pure.
/// </summary>
internal static class ProfileFields
{
    /// <summary>The fields of <paramref name="section"/> that aren't <paramref name="known"/>, each a mistake: a typo would otherwise be ignored.</summary>
    public static Result<Unit, Errors> CheckFields(JsonElement section, string path, IReadOnlyList<string> known)
    {
        Errors unknown = section.EnumerateObject()
            .Where(property => !known.Contains(property.Name, StringComparer.Ordinal))
            .Select(property => $"{Join(path, property.Name)}: Unknown field (known: {string.Join(", ", known)})")
            .ToList();
        if (unknown.Count > 0)
        {
            return new Result<Unit, Errors>.Failure(unknown);
        }

        return new Result<Unit, Errors>.Success(Unit.Value);
    }

    public static Result<JsonElement, Errors> ObjectField(JsonElement parent, string parentPath, string name)
    {
        var path = Join(parentPath, name);
        return from element in Field(parent, parentPath, name)
               from section in RequireObject(element, path)
               select section;
    }

    /// <summary>A string field, parsed with <paramref name="parse"/>: a value object's <c>Parse</c>.</summary>
    public static Result<T, Errors> StringField<T>(
        JsonElement parent,
        string parentPath,
        string name,
        Func<string, Result<T, string>> parse)
    {
        var path = Join(parentPath, name);
        return from element in Field(parent, parentPath, name)
               from text in RequireString(element, path)
               from value in parse(text).MapError(error => ToErrors($"{path}: {error}"))
               select value;
    }

    /// <summary>A whole-number field, parsed with <paramref name="parse"/>: a value object's <c>Parse</c>.</summary>
    public static Result<T, Errors> IntegerField<T>(
        JsonElement parent,
        string parentPath,
        string name,
        Func<int, Result<T, string>> parse)
    {
        var path = Join(parentPath, name);
        return from element in Field(parent, parentPath, name)
               from number in RequireInteger(element, path)
               from value in parse(number).MapError(error => ToErrors($"{path}: {error}"))
               select value;
    }

    public static Result<JsonElement, Errors> Field(JsonElement parent, string parentPath, string name)
    {
        var path = Join(parentPath, name);
        var found = OptionalField(parent, name);
        return found.Match(
            some => Succeed(some.Value),
            none => Fail<JsonElement>($"{path}: Missing"));
    }

    public static Option<JsonElement> OptionalField(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            return new Option<JsonElement>.None();
        }

        return new Option<JsonElement>.Some(value);
    }

    public static Result<JsonElement, Errors> RequireObject(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return Fail<JsonElement>($"{path}: Must be an object");
        }

        return Succeed(element);
    }

    public static Result<string, Errors> RequireString(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            return Fail<string>($"{path}: Must be a string");
        }

        var text = element.GetString() ?? string.Empty;
        return Succeed(text);
    }

    public static Result<int, Errors> RequireInteger(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var number))
        {
            return Fail<int>($"{path}: Must be a whole number");
        }

        return Succeed(number);
    }

    public static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    public static Errors ToErrors(string error) => [error];

    public static Result<T, Errors> Succeed<T>(T value) => new Result<T, Errors>.Success(value);

    public static Result<T, Errors> Fail<T>(string error)
    {
        var errors = ToErrors(error);
        return new Result<T, Errors>.Failure(errors);
    }

    public static Option<T> ToSome<T>(T value) => new Option<T>.Some(value);

    public static Result<Option<T>, Errors> SucceedWithNone<T>()
    {
        var none = new Option<T>.None();
        return new Result<Option<T>, Errors>.Success(none);
    }
}
