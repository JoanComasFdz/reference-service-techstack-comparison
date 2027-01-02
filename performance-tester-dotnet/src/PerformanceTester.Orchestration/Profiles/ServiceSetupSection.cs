using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;
using static PerformanceTester.Orchestration.Profiles.ProfileFields;
using Errors = System.Collections.Generic.IReadOnlyList<string>;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Reads a profile's <c>service</c> section: how the tester builds and starts the service itself. Relative folders and
/// files are relative to the profile's own folder. Pure.
/// </summary>
internal static class ServiceSetupSection
{
    private const string Path = "service";
    private const string DefaultStartTimeout = "60s";

    private static readonly string[] ServiceFields = ["build", "start", "environment", "readyLine", "startTimeout", "seed"];

    private static readonly string[] CommandFields = ["command", "arguments", "folder"];

    /// <summary>The section's setup, or every mistake in it.</summary>
    public static Result<ServiceSetup, Errors> Parse(JsonElement section, WorkingFolder profileFolder)
    {
        var known = CheckFields(section, Path, ServiceFields);
        var build = ParseBuild(section, profileFolder);
        var start = from element in ObjectField(section, Path, "start")
                    from command in ParseCommand(element, "service.start", profileFolder)
                    select command;
        var environment = ParseEnvironment(section);
        var readyLine = ParseOptionalString(section, "readyLine", ReadyLine.Parse);
        var timeout = ParseStartTimeout(section);
        var seed = ParseOptionalString(section, "seed", text => ParseSeed(text, profileFolder));
        var parsed = Validation.Combine(
            known,
            build,
            start,
            environment,
            readyLine,
            timeout,
            seed,
            (_, b, s, e, r, t, f) => new ServiceSetup(b, s, e, r, t, f));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<IReadOnlyList<LaunchCommand>, Errors> ParseBuild(JsonElement section, WorkingFolder profileFolder)
    {
        const string BuildPath = "service.build";
        var found = OptionalField(section, "build");
        return found.Match(
            some => ParseBuildSteps(some.Value, BuildPath, profileFolder),
            none => Succeed<IReadOnlyList<LaunchCommand>>([]));
    }

    private static Result<IReadOnlyList<LaunchCommand>, Errors> ParseBuildSteps(JsonElement steps, string path, WorkingFolder profileFolder)
    {
        if (steps.ValueKind != JsonValueKind.Array)
        {
            return Fail<IReadOnlyList<LaunchCommand>>($"{path}: Must be an array of commands");
        }

        var parsed = steps.EnumerateArray()
            .Select((step, index) => ParseBuildStep(step, $"{path}[{index}]", profileFolder))
            .ToList();
        var all = Validation.All(parsed);
        return all.MapError(Validation.Flatten);
    }

    private static Result<LaunchCommand, Errors> ParseBuildStep(JsonElement step, string path, WorkingFolder profileFolder) =>
        from element in RequireObject(step, path)
        from command in ParseCommand(element, path, profileFolder)
        select command;

    private static Result<LaunchCommand, Errors> ParseCommand(JsonElement command, string path, WorkingFolder profileFolder)
    {
        var known = CheckFields(command, path, CommandFields);
        var name = StringField(command, path, "command", CommandName.Parse);
        var arguments = ParseArguments(command, path);
        var folder = ParseFolder(command, path, profileFolder);
        var parsed = Validation.Combine(known, name, arguments, folder, (_, n, a, f) => new LaunchCommand(n, a, f));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<IReadOnlyList<string>, Errors> ParseArguments(JsonElement command, string path)
    {
        var argumentsPath = $"{path}.arguments";
        var found = OptionalField(command, "arguments");
        return found.Match(
            some => ReadStrings(some.Value, argumentsPath),
            none => Succeed<IReadOnlyList<string>>([]));
    }

    private static Result<IReadOnlyList<string>, Errors> ReadStrings(JsonElement array, string path)
    {
        var isStrings = array.ValueKind == JsonValueKind.Array
            && array.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String);
        if (!isStrings)
        {
            return Fail<IReadOnlyList<string>>($"{path}: Must be an array of strings");
        }

        IReadOnlyList<string> values = array.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToList();
        return Succeed(values);
    }

    private static Result<WorkingFolder, Errors> ParseFolder(JsonElement command, string path, WorkingFolder profileFolder)
    {
        var folderPath = $"{path}.folder";
        var found = OptionalField(command, "folder");
        return found.Match(
            some => from text in RequireString(some.Value, folderPath)
                    from folder in ResolveFolder(text, folderPath, profileFolder)
                    select folder,
            none => Succeed(profileFolder));
    }

    private static Result<WorkingFolder, Errors> ResolveFolder(string text, string path, WorkingFolder profileFolder)
    {
        var resolved = ResolvePath(text, profileFolder);
        var folder = WorkingFolder.Parse(resolved);
        return folder.MapError(error => ToErrors($"{path}: {error}"));
    }

    private static Result<IReadOnlyList<EnvironmentSetting>, Errors> ParseEnvironment(JsonElement section)
    {
        const string EnvironmentPath = "service.environment";
        var found = OptionalField(section, "environment");
        return found.Match(
            some => from variables in RequireObject(some.Value, EnvironmentPath)
                    from settings in ParseVariables(variables, EnvironmentPath)
                    select settings,
            none => Succeed<IReadOnlyList<EnvironmentSetting>>([]));
    }

    private static Result<IReadOnlyList<EnvironmentSetting>, Errors> ParseVariables(JsonElement variables, string path)
    {
        var parsed = variables.EnumerateObject()
            .Select(variable => ParseVariable(variable, $"{path}.{variable.Name}"))
            .ToList();
        var all = Validation.All(parsed);
        return all.MapError(Validation.Flatten);
    }

    private static Result<EnvironmentSetting, Errors> ParseVariable(JsonProperty variable, string path)
    {
        var name = EnvironmentVariableName.Parse(variable.Name).MapError(error => ToErrors($"{path}: {error}"));
        var value = from text in RequireString(variable.Value, path)
                    from template in EnvironmentValue.Parse(text).MapError(error => ToErrors($"{path}: {error}"))
                    select template;
        var parsed = Validation.Combine(name, value, (n, v) => new EnvironmentSetting(n, v));
        return parsed.MapError(Validation.Flatten);
    }

    private static Result<Option<T>, Errors> ParseOptionalString<T>(JsonElement section, string name, Func<string, Result<T, string>> parse)
    {
        var path = $"{Path}.{name}";
        var found = OptionalField(section, name);
        return found.Match(
            some => from text in RequireString(some.Value, path)
                    from value in parse(text).MapError(error => ToErrors($"{path}: {error}"))
                    select ToSome(value),
            none => SucceedWithNone<T>());
    }

    private static Result<StartTimeout, Errors> ParseStartTimeout(JsonElement section)
    {
        var typed = ParseOptionalString(section, "startTimeout", StartTimeout.Parse);
        // The default is a valid duration.
        var fallback = StartTimeout.Parse(DefaultStartTimeout).OrThrow();
        return typed.Select(timeout => timeout.ValueOr(fallback));
    }

    private static Result<SeedFile, string> ParseSeed(string text, WorkingFolder profileFolder)
    {
        var resolved = ResolvePath(text, profileFolder);
        return SeedFile.Parse(resolved);
    }

    /// <summary><paramref name="text"/> as an absolute path: relative to the profile's folder unless it is absolute already.</summary>
    private static string ResolvePath(string text, WorkingFolder profileFolder)
    {
        var trimmed = text.Trim();
        return trimmed.Length == 0 ? trimmed : System.IO.Path.GetFullPath(trimmed, profileFolder.Value);
    }
}
