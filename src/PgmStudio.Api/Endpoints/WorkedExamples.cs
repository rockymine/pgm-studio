using System.Reflection;
using System.Text.Json;

namespace PgmStudio.Api.Endpoints;

/// <summary>The worked examples of <c>docs/examples/</c>, one file each, as the API carries them.</summary>
public static class WorkedExamples
{
    /// <summary>One example.</summary>
    /// <param name="Name">The file's name, unique over all groups.</param>
    /// <param name="Group">The folder it stands in.</param>
    /// <param name="Summary">One sentence saying what it shows.</param>
    /// <param name="Verb">The verb it is sent with, or null.</param>
    /// <param name="Route">The route and query it is sent to, or null.</param>
    /// <param name="Shape">The schema it is a document of, or null.</param>
    /// <param name="Json">The body.</param>
    public sealed record Example(string Name, string Group, string Summary, string? Verb, string? Route,
        string? Shape, string Json)
    {
        /// <summary>The route without its query string, which is the path the schema files it under.</summary>
        public string? Path => Route?.Split('?')[0];

        public override string ToString() => $"{Group}/{Name}";
    }

    private const string Prefix = "examples/";

    /// <summary>The example a file states, or a <see cref="FormatException"/> naming what it lacks.</summary>
    /// <param name="path">The file as <c>group/name.json</c>.</param>
    /// <param name="content">What it holds.</param>
    public static Example Of(string path, string content)
    {
        var parts = path.Split('/');
        if (parts.Length != 2 || !parts[1].EndsWith(".json", StringComparison.Ordinal))
            throw new FormatException($"{path} is not a <group>/<name>.json file");

        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;
        var unknown = root.EnumerateObject().Select(property => property.Name)
            .Except(["summary", "route", "shape", "body"]).ToList();
        if (unknown.Count > 0) throw new FormatException($"{path} states {string.Join(", ", unknown)}, which no example has");

        var summary = root.TryGetProperty("summary", out var said) ? said.GetString() : null;
        var routed = root.TryGetProperty("route", out var route);
        var shaped = root.TryGetProperty("shape", out var shape);
        if (string.IsNullOrWhiteSpace(summary)) throw new FormatException($"{path} states no summary");
        if (routed == shaped) throw new FormatException($"{path} states a route or a shape, exactly one of them");
        if (!root.TryGetProperty("body", out var body) || body.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
            throw new FormatException($"{path} states no JSON body");

        var sent = routed ? route.GetString()!.Split(' ', 2) : null;
        if (sent is { Length: not 2 }) throw new FormatException($"{path} states a route with no verb before it");
        return new Example(parts[1][..^".json".Length], parts[0], summary,
            sent?[0], sent?[1], shaped ? shape.GetString() : null, body.GetRawText());
    }

    private static List<Example> Read()
    {
        var assembly = typeof(WorkedExamples).Assembly;
        var examples = new List<Example>();
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith(Prefix)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            examples.Add(Of(name[Prefix.Length..].Replace('\\', '/'), reader.ReadToEnd()));
        }
        return [.. examples.OrderBy(example => example.Group, StringComparer.Ordinal)
            .ThenBy(example => example.Name, StringComparer.Ordinal)];
    }

    /// <summary>Every example, ordered by group and name.</summary>
    public static IReadOnlyList<Example> All { get; } = Read();

    /// <summary>The groups an example stands in.</summary>
    public static string[] Groups { get; } =
        [.. All.Select(example => example.Group).Distinct(StringComparer.Ordinal)];
}
