using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using PerformanceTester.Functional;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using Errors = System.Collections.Generic.IReadOnlyList<string>;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Turns a profile's YAML text into the JSON tree <see cref="ProfileSections"/> reads. A JSON profile is YAML too, so it
/// reads the same. Plain scalars take their type from YAML 1.2's core schema: <c>201</c> is a number, <c>true</c> a
/// boolean, <c>null</c>, <c>~</c> or nothing is null, anything else a string; a quoted scalar is always a string.
/// </summary>
internal static partial class ProfileYaml
{
    private const string StringTag = "tag:yaml.org,2002:str";

    /// <summary>The profile's one document as a JSON tree, or why the text isn't a YAML profile.</summary>
    public static Result<JsonElement, Errors> ToJson(string yaml)
    {
        var loaded = Load(yaml);
        return from document in loaded
               from tree in ToTree(document)
               select tree;
    }

    private static Result<YamlNode, Errors> Load(string yaml)
    {
        var stream = new YamlStream();
        try
        {
            using var reader = new StringReader(yaml);
            stream.Load(reader);
        }
        catch (YamlException ex)
        {
            return Fail<YamlNode>($"The profile is not valid YAML: {ex.Message}");
        }

        if (stream.Documents.Count != 1)
        {
            var count = stream.Documents.Count.ToString(CultureInfo.InvariantCulture);
            return Fail<YamlNode>($"The profile must be one YAML document (found: {count})");
        }

        var root = stream.Documents[0].RootNode;
        return new Result<YamlNode, Errors>.Success(root);
    }

    /// <summary>The tree, once every key is a name: JSON has no other kind of key.</summary>
    private static Result<JsonElement, Errors> ToTree(YamlNode root)
    {
        var badKeys = FindKeysThatAreNotNames(root, "The profile");
        if (badKeys.Count > 0)
        {
            return new Result<JsonElement, Errors>.Failure(badKeys);
        }

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            Write(root, writer);
        }

        var bytes = buffer.ToArray();
        var tree = JsonElement.Parse(bytes);
        return new Result<JsonElement, Errors>.Success(tree);
    }

    private static Errors FindKeysThatAreNotNames(YamlNode node, string path) => node switch
    {
        YamlMappingNode mapping => mapping.Children
            .SelectMany(child => FindKeysThatAreNotNames(child.Key, child.Value, path))
            .ToList(),
        YamlSequenceNode sequence => sequence.Children
            .SelectMany((item, index) => FindKeysThatAreNotNamesInItem(item, path, index))
            .ToList(),
        _ => [],
    };

    private static Errors FindKeysThatAreNotNames(YamlNode key, YamlNode value, string path) => key switch
    {
        YamlScalarNode { Value: { } name } => FindKeysThatAreNotNamesUnder(value, path, name),
        _ => [$"{path}: A key must be a name"],
    };

    private static Errors FindKeysThatAreNotNamesInItem(YamlNode item, string path, int index)
    {
        var itemPath = $"{path}[{index.ToString(CultureInfo.InvariantCulture)}]";
        return FindKeysThatAreNotNames(item, itemPath);
    }

    private static Errors FindKeysThatAreNotNamesUnder(YamlNode value, string path, string name)
    {
        var valuePath = Join(path, name);
        return FindKeysThatAreNotNames(value, valuePath);
    }

    private static void Write(YamlNode node, Utf8JsonWriter writer)
    {
        switch (node)
        {
            case YamlMappingNode mapping:
                WriteMapping(mapping, writer);
                break;
            case YamlSequenceNode sequence:
                WriteSequence(sequence, writer);
                break;
            case YamlScalarNode scalar:
                WriteScalar(scalar, writer);
                break;
            default:
                // A loaded stream holds only these three: aliases are resolved to the nodes they name.
                throw new InvalidOperationException($"Unexpected YAML node {node.NodeType}");
        }
    }

    private static void WriteMapping(YamlMappingNode mapping, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        foreach (var (key, value) in mapping.Children)
        {
            // FindKeysThatAreNotNames checked that every key is a named scalar.
            var name = ((YamlScalarNode)key).Value!;
            writer.WritePropertyName(name);
            Write(value, writer);
        }

        writer.WriteEndObject();
    }

    private static void WriteSequence(YamlSequenceNode sequence, Utf8JsonWriter writer)
    {
        writer.WriteStartArray();
        foreach (var item in sequence.Children)
        {
            Write(item, writer);
        }

        writer.WriteEndArray();
    }

    private static void WriteScalar(YamlScalarNode scalar, Utf8JsonWriter writer)
    {
        var text = scalar.Value ?? string.Empty;
        var taggedString = !scalar.Tag.IsEmpty && scalar.Tag.Value == StringTag;
        var plain = scalar.Style is ScalarStyle.Plain or ScalarStyle.Any && !taggedString;
        if (!plain)
        {
            writer.WriteStringValue(text);
        }
        else if (NullPattern().IsMatch(text))
        {
            writer.WriteNullValue();
        }
        else if (BooleanPattern().IsMatch(text))
        {
            var isTrue = text.Equals("true", StringComparison.OrdinalIgnoreCase);
            writer.WriteBooleanValue(isTrue);
        }
        else if (IntegerPattern().IsMatch(text) && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
        {
            writer.WriteNumberValue(integer);
        }
        else if (FloatPattern().IsMatch(text))
        {
            var number = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            writer.WriteNumberValue(number);
        }
        else
        {
            writer.WriteStringValue(text);
        }
    }

    private static string Join(string path, string name) => path == "The profile" ? name : $"{path}.{name}";

    private static Result<T, Errors> Fail<T>(string error)
    {
        Errors errors = [error];
        return new Result<T, Errors>.Failure(errors);
    }

    [GeneratedRegex("^(|~|null|Null|NULL)$")]
    private static partial Regex NullPattern();

    [GeneratedRegex("^(true|True|TRUE|false|False|FALSE)$")]
    private static partial Regex BooleanPattern();

    [GeneratedRegex("^[-+]?[0-9]+$")]
    private static partial Regex IntegerPattern();

    [GeneratedRegex(@"^[-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?$")]
    private static partial Regex FloatPattern();
}
