using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>Finds members anywhere in the studio's code that hold one body under two names.</summary>
public sealed class Twins : IDebtFamily
{
    /// <summary>The folders read for bodies: the studio's projects and its tools, not its tests or its frozen migrations.</summary>
    public static readonly IReadOnlyList<string> Folders = ["src", "tools"];

    private static readonly string[] Left = ["src/PgmStudio.Migrations/"];

    /// <inheritdoc/>
    public string Name => "twins";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.Twin];

    /// <inheritdoc/>
    public IReadOnlySet<string> Gated { get; } = new HashSet<string> { CodeShape.Twin.Id };

    /// <inheritdoc/>
    public Run Find(Repository repository)
    {
        var files = Files(repository).ToList();
        var bodies = files.SelectMany(file => Code.Bodies(repository, file)).Where(body => body.Tokens >= Code.BodyTokens).ToList();
        var hits = new List<Hit>();
        foreach (var group in bodies.GroupBy(body => body.Shape).Where(group => group.Select(body => body.Key).Distinct().Count() > 1))
        {
            var members = group.DistinctBy(body => (body.File, body.Key)).ToList();
            if (members.All(body => body.File.StartsWith("src/PgmStudio.Geom/", StringComparison.Ordinal))) continue;
            foreach (var body in members)
                hits.Add(new Hit(CodeShape.Twin, body.File, body.Line, body.Key,
                    $"holds the body of {string.Join(", ", members.Where(other => other != body).Select(other => $"{other.Key} ({other.File})").Take(3))}"));
        }
        return new Run(hits, files.Count, []);
    }

    /// <summary>The C# files whose bodies are compared.</summary>
    public static IEnumerable<string> Files(Repository repository) => Folders
        .SelectMany(folder => repository.FilesUnder(folder, ".cs"))
        .Where(file => !Left.Any(prefix => file.StartsWith(prefix, StringComparison.Ordinal)));
}
