using System.Reflection;
using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure;

/// <summary>
/// E2E-TEST-CODE-RULES.md, rules a and g, checked on every scenario without running one: where it lives, its class,
/// its methods, and the shape of each body (read from the scenarios' own source, embedded in the assembly).
/// </summary>
public sealed partial class ScenarioShapeTests
{
    private const string ScenariosNamespace = "PerformanceTester.Cli.E2E.Scenarios";

    // What a scenario never calls itself: BaseE2E and the Infrastructure classes do it for it (rule a).
    private static readonly string[] s_forbidden =
    [
        "Assert.", "Process", "Task.Delay", "Thread.Sleep", "Console.", "File.", "Directory.", "HttpClient",
        "ConnectionFactory", "Environment."
    ];

    public static TheoryData<string> ListScenarioFiles()
    {
        var files = ReadSources().Keys;
        return new(files);
    }

    public static TheoryData<string> ListScenarioMethods()
    {
        var methods = FindScenarioClasses().SelectMany(type => FindScenarioMethods(type).Select(method => $"{type.Name}.{method.Name}"));
        return new(methods);
    }

    [Fact]
    public void TheE2EProject_HasScenarios()
    {
        var sources = ReadSources();
        Assert.NotEmpty(sources);
        var classes = FindScenarioClasses();
        Assert.NotEmpty(classes);
    }

    [Theory]
    [MemberData(nameof(ListScenarioFiles))]
    public void AScenarioFile_IsItsClassInAFolderOfItsOwnUnderItsDomain(string file)
    {
        // Scenarios/<Domain>/<Topic>/<Topic>Tests.cs
        var parts = file.Split('/');
        Assert.True(parts.Length == 4, $"{file} isn't in Scenarios/<Domain>/<Topic>/<Topic>Tests.cs.");
        var (domain, topic, fileName) = (parts[1], parts[2], parts[3]);
        Assert.True(fileName == $"{topic}Tests.cs", $"{file}: its file isn't named after its folder ({topic}Tests.cs).");

        var source = ReadSources()[file];
        Assert.True(
            source.Contains($"namespace {ScenariosNamespace}.{domain};", StringComparison.Ordinal),
            $"{file}: its namespace isn't its domain folder's ({ScenariosNamespace}.{domain}).");
        Assert.True(
            source.Contains($"public sealed class {topic}Tests(ITestOutputHelper output) : BaseE2E(output)", StringComparison.Ordinal),
            $"{file}: its class isn't \"public sealed class {topic}Tests(ITestOutputHelper output) : BaseE2E(output)\".");
    }

    [Theory]
    [MemberData(nameof(ListScenarioMethods))]
    public void AScenario_IsAnAsyncFactNamedAchievementThenSituation(string scenario)
    {
        var method = FindMethod(scenario);
        Assert.True(method.GetCustomAttribute<FactAttribute>() is not null, $"{scenario} isn't a [Fact].");
        Assert.True(method.ReturnType == typeof(Task), $"{scenario} doesn't return Task.");
        Assert.True(method.GetParameters().Length == 0, $"{scenario} takes parameters.");
        var parts = method.Name.Split('_');
        Assert.True(
            parts.Length == 2 && parts.All(part => part.Length > 0),
            $"{scenario}: its name is Achievement_Situation, what the user achieves and when, with one underscore between.");
    }

    [Theory]
    [MemberData(nameof(ListScenarioMethods))]
    public void AScenario_IsAGivenThenWhenAndThenRounds(string scenario)
    {
        var body = ReadBody(scenario);
        var initials = Round().Matches(body).Select(match => match.Groups[1].Value[0]);
        var rounds = string.Concat(initials);
        Assert.True(
            GivenWhenThen().IsMatch(rounds),
            $"{scenario}: its comments are {rounds}, but // Given once (or none), then a // When and a // Then for " +
            "each round, were expected.");
    }

    [Theory]
    [MemberData(nameof(ListScenarioMethods))]
    public void AScenario_CallsOnlyTheInfrastructure(string scenario)
    {
        var body = ReadBody(scenario);
        // Only code counts: a comment or a string may say "Process" or "File." in prose.
        var code = CommentOrString().Replace(body, string.Empty);
        var used = s_forbidden.Where(token => Uses(code, token)).ToList();
        Assert.True(used.Count == 0, $"{scenario} uses {string.Join(", ", used)}: that belongs in Infrastructure/.");
    }

    [Theory]
    [MemberData(nameof(ListScenarioMethods))]
    public void AScenario_ReadsAndAssertsOnSeparateLines(string scenario)
    {
        var body = ReadBody(scenario);
        Assert.True(
            !body.Contains("Asserting.That(await", StringComparison.Ordinal),
            $"{scenario} reads inside Asserting.That(…): read into a variable first, then assert on it.");
        var then = body.IndexOf("// Then", StringComparison.Ordinal);
        Assert.True(
            then < 0 || !body[..then].Contains("Asserting.That(", StringComparison.Ordinal),
            $"{scenario} asserts before its // Then.");
    }

    // The token as a whole name: "Process" matches Process.Start, not ProcessMonitor or StartProcessAsync.
    private static bool Uses(string code, string token)
    {
        var escaped = Regex.Escape(token);
        var end = token.EndsWith('.') ? string.Empty : @"\b";
        var pattern = $@"(?<![\w.]){escaped}{end}";
        return Regex.IsMatch(code, pattern);
    }

    private static IReadOnlyList<Type> FindScenarioClasses()
    {
        var classes = typeof(ScenarioShapeTests).Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith(ScenariosNamespace, StringComparison.Ordinal) == true
                           && type.IsClass && !type.IsNested)
            .ToList();
        foreach (var type in classes)
        {
            Assert.True(type.IsSealed && type.IsSubclassOf(typeof(BaseE2E)), $"{type.Name} isn't a sealed BaseE2E.");
        }

        return classes;
    }

    private static IEnumerable<MethodInfo> FindScenarioMethods(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    private static MethodInfo FindMethod(string scenario)
    {
        var (typeName, methodName) = (scenario.Split('.')[0], scenario.Split('.')[1]);
        return FindScenarioClasses().Single(type => type.Name == typeName).GetMethod(methodName)!;
    }

    private static string ReadBody(string scenario)
    {
        var (typeName, methodName) = (scenario.Split('.')[0], scenario.Split('.')[1]);
        var source = ReadSources().Single(file => file.Key.EndsWith($"/{typeName}.cs", StringComparison.Ordinal)).Value;
        var start = source.IndexOf($"public async Task {methodName}()", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{scenario} isn't declared as \"public async Task {methodName}()\".");

        var open = source.IndexOf('{', start);
        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            depth += source[i] switch { '{' => 1, '}' => -1, _ => 0 };
            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"{scenario}: its body never closes.");
    }

    private static Dictionary<string, string> ReadSources()
    {
        var assembly = typeof(ScenarioShapeTests).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Scenarios/", StringComparison.Ordinal))
            .ToDictionary(
                name => name,
                name =>
                {
                    var stream = assembly.GetManifestResourceStream(name)!;
                    using var reader = new StreamReader(stream);
                    return reader.ReadToEnd();
                });
    }

    [GeneratedRegex(@"^\s*// (Given|When|Then)\s*$", RegexOptions.Multiline)]
    private static partial Regex Round();

    [GeneratedRegex(@"//[^\n]*|""(?:\\.|[^""\\])*""")]
    private static partial Regex CommentOrString();

    [GeneratedRegex("^G?(WT)+$")]
    private static partial Regex GivenWhenThen();
}
