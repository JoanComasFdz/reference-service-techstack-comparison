using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using Errors = System.Collections.Generic.IReadOnlyList<string>;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Reads a <see cref="ServiceProfile"/> from its JSON text: every field is checked, and every mistake is listed with
/// where it is, such as <c>api.write.expectedStatus: Expected status must be between 100 and 599 (got: 2010)</c>.
/// </summary>
/// <remarks>
/// A body is a JSON value, sent compacted (placeholders go inside its strings), or a string, sent as it is (for a
/// placeholder outside a JSON string, or a body that isn't JSON).
/// </remarks>
internal static class ProfileJson
{
    private static readonly string[] ProfileFields = ["events", "api"];

    private static readonly string[] EventsFields = ["exchange", "publish", "replies"];

    private static readonly string[] PublishFields = ["routingKey", "body"];

    private static readonly string[] RepliesFields = ["routingKey"];

    private static readonly string[] ApiFields = ["read", "write"];

    private static readonly string[] EndpointFields = ["method", "path", "body", "expectedStatus", "integerField"];

    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    private static readonly JsonWriterOptions CompactWriting = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The profile in <paramref name="json"/>, or every mistake in it.</summary>
    public static Result<ServiceProfile, Errors> Parse(string json) =>
        from root in ReadRoot(json)
        from profile in ParseProfile(root)
        select profile;

    private static Result<JsonElement, Errors> ReadRoot(string json)
    {
        try
        {
            var root = JsonElement.Parse(json);
            return RequireObject(root, "The profile");
        }
        catch (JsonException ex)
        {
            return Fail<JsonElement>($"The profile is not valid JSON: {ex.Message}");
        }
    }

    private static Result<ServiceProfile, Errors> ParseProfile(JsonElement root)
    {
        var known = CheckFields(root, string.Empty, ProfileFields);
        var events = from section in ObjectField(root, string.Empty, "events")
                     from parsed in ParseEvents(section)
                     select parsed;
        var api = from section in ObjectField(root, string.Empty, "api")
                  from parsed in ParseApi(section)
                  select parsed;
        var profile = Validation.Combine(known, events, api, BuildProfile);
        return profile.MapError(Validation.Flatten);
    }

    private static ServiceProfile BuildProfile(Unit known, EventsSection events, ApiSection api) =>
        new(events.Exchange, events.Published, events.Replies, api.Read, api.Write);

    private static Result<EventsSection, Errors> ParseEvents(JsonElement events)
    {
        const string Path = "events";
        var known = CheckFields(events, Path, EventsFields);
        var exchange = StringField(events, Path, "exchange", ExchangeName.Parse);
        var published = from section in ObjectField(events, Path, "publish")
                        from message in ParsePublish(section)
                        select message;
        var replies = from section in ObjectField(events, Path, "replies")
                      from key in ParseReplies(section)
                      select key;
        var parsed = Validation.Combine(known, exchange, published, replies, (_, e, p, r) => new EventsSection(e, p, r));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<EventMessage, Errors> ParsePublish(JsonElement publish)
    {
        const string Path = "events.publish";
        var known = CheckFields(publish, Path, PublishFields);
        var routingKey = StringField(publish, Path, "routingKey", RoutingKey.Parse);
        var body = from element in Field(publish, Path, "body")
                   from template in ParseBody(element, "events.publish.body")
                   select template;
        var parsed = Validation.Combine(known, routingKey, body, (_, key, template) => new EventMessage(key, template));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<RoutingKey, Errors> ParseReplies(JsonElement replies)
    {
        const string Path = "events.replies";
        var known = CheckFields(replies, Path, RepliesFields);
        var routingKey = StringField(replies, Path, "routingKey", RoutingKey.Parse);
        var parsed = Validation.Combine(known, routingKey, (_, key) => key);
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<ApiSection, Errors> ParseApi(JsonElement api)
    {
        const string Path = "api";
        var known = CheckFields(api, Path, ApiFields);
        var read = from section in ObjectField(api, Path, "read")
                   from endpoint in ParseEndpoint(section, "api.read")
                   select endpoint;
        var write = from section in ObjectField(api, Path, "write")
                    from endpoint in ParseEndpoint(section, "api.write")
                    select endpoint;
        var parsed = Validation.Combine(known, read, write, (_, r, w) => new ApiSection(r, w));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<ApiEndpoint, Errors> ParseEndpoint(JsonElement endpoint, string path)
    {
        var known = CheckFields(endpoint, path, EndpointFields);
        var method = StringField(endpoint, path, "method", ParseMethod);
        var apiPath = StringField(endpoint, path, "path", ApiPath.Parse);
        var body = ParseOptionalBody(endpoint, path);
        var status = IntegerField(endpoint, path, "expectedStatus", ExpectedStatus.Parse);
        var integerField = ParseOptionalResponseField(endpoint, path);
        var parsed = Validation.Combine(
            known,
            method,
            apiPath,
            body,
            status,
            integerField,
            (_, m, p, b, s, i) => new ApiEndpoint(m, p, b, s, i));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<HttpMethod, string> ParseMethod(string text)
    {
        if (!Methods.Contains(text, StringComparer.Ordinal))
        {
            var known = string.Join(", ", Methods);
            return new Result<HttpMethod, string>.Failure($"Method must be one of {known} (got: '{text}')");
        }

        var method = new HttpMethod(text);
        return new Result<HttpMethod, string>.Success(method);
    }

    private static Result<Option<PayloadTemplate>, Errors> ParseOptionalBody(JsonElement endpoint, string path)
    {
        var bodyPath = Join(path, "body");
        var found = OptionalField(endpoint, "body");
        return found.Match(
            some => ParseBody(some.Value, bodyPath).Select(ToSome),
            none => SucceedWithNone<PayloadTemplate>());
    }

    private static Result<Option<ResponseField>, Errors> ParseOptionalResponseField(JsonElement endpoint, string path)
    {
        var fieldPath = Join(path, "integerField");
        var found = OptionalField(endpoint, "integerField");
        return found.Match(
            some => ParseResponseField(some.Value, fieldPath),
            none => SucceedWithNone<ResponseField>());
    }

    private static Result<Option<ResponseField>, Errors> ParseResponseField(JsonElement element, string path) =>
        from text in RequireString(element, path)
        from field in ResponseField.Parse(text).MapError(error => ToErrors($"{path}: {error}"))
        select ToSome(field);

    /// <summary>A body: a JSON string is the template's text as it is, any other JSON value is sent compacted.</summary>
    private static Result<PayloadTemplate, Errors> ParseBody(JsonElement body, string path)
    {
        var text = body.ValueKind == JsonValueKind.String ? body.GetString() ?? string.Empty : WriteCompact(body);
        var template = PayloadTemplate.Parse(text);
        return template.MapError(error => ToErrors($"{path}: {error}"));
    }

    private static string WriteCompact(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, CompactWriting))
        {
            element.WriteTo(writer);
        }

        var bytes = stream.ToArray();
        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>The fields of <paramref name="section"/> that aren't <paramref name="known"/>, each a mistake: a typo would otherwise be ignored.</summary>
    private static Result<Unit, Errors> CheckFields(JsonElement section, string path, IReadOnlyList<string> known)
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

    private static Result<JsonElement, Errors> ObjectField(JsonElement parent, string parentPath, string name)
    {
        var path = Join(parentPath, name);
        return from element in Field(parent, parentPath, name)
               from section in RequireObject(element, path)
               select section;
    }

    /// <summary>A string field, parsed with <paramref name="parse"/>: a value object's <c>Parse</c>.</summary>
    private static Result<T, Errors> StringField<T>(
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
    private static Result<T, Errors> IntegerField<T>(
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

    private static Result<JsonElement, Errors> Field(JsonElement parent, string parentPath, string name)
    {
        var path = Join(parentPath, name);
        var found = OptionalField(parent, name);
        return found.Match(
            some => Succeed(some.Value),
            none => Fail<JsonElement>($"{path}: Missing"));
    }

    private static Option<JsonElement> OptionalField(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            return new Option<JsonElement>.None();
        }

        return new Option<JsonElement>.Some(value);
    }

    private static Result<JsonElement, Errors> RequireObject(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return Fail<JsonElement>($"{path}: Must be an object");
        }

        return Succeed(element);
    }

    private static Result<string, Errors> RequireString(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            return Fail<string>($"{path}: Must be a string");
        }

        var text = element.GetString() ?? string.Empty;
        return Succeed(text);
    }

    private static Result<int, Errors> RequireInteger(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var number))
        {
            return Fail<int>($"{path}: Must be a whole number");
        }

        return Succeed(number);
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private static Errors ToErrors(string error) => [error];

    private static Result<T, Errors> Succeed<T>(T value) => new Result<T, Errors>.Success(value);

    private static Result<T, Errors> Fail<T>(string error)
    {
        var errors = ToErrors(error);
        return new Result<T, Errors>.Failure(errors);
    }

    private static Option<T> ToSome<T>(T value) => new Option<T>.Some(value);

    private static Result<Option<T>, Errors> SucceedWithNone<T>()
    {
        var none = new Option<T>.None();
        return new Result<Option<T>, Errors>.Success(none);
    }

    private sealed record EventsSection(ExchangeName Exchange, EventMessage Published, RoutingKey Replies);

    private sealed record ApiSection(ApiEndpoint Read, ApiEndpoint Write);
}
