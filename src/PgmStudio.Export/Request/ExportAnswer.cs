using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>What an export hears of a map, moment by moment; a moment not come to is null.</summary>
/// <param name="Stage">What the build said, its own refusal first.</param>
/// <param name="List">What the stored documents say; empty where the world is its own.</param>
/// <param name="File">What the map file breaks.</param>
/// <param name="Map">What the finished map breaks.</param>
/// <param name="Walk">The walk over the built world, or null where none was judged.</param>
public sealed record ExportAnswer(IReadOnlyList<Finding> Stage, Findings? List = null, Findings? File = null, Findings? Map = null, MapWalk? Walk = null)
{
    /// <summary>The criteria the finished map meets, each with the id it was judged on.</summary>
    public IReadOnlySet<(string Name, string Subject)> Met { get; init; } = new HashSet<(string, string)>();

    /// <summary>The build in words, as a report names it where it was not asked.</summary>
    public const string OfBuild = "the build";

    /// <summary>The checks of the stored documents in words, as a report names them where they were not asked.</summary>
    public const string OfDocuments = "the stored documents";

    /// <summary>The checks of the map file in words, as a report names them where they were not asked.</summary>
    public const string OfFile = "the map file";

    /// <summary>The checks of the finished map in words, as a report names them where they were not asked.</summary>
    public const string OfMap = "the built map";

    /// <summary>Every finding, moment by moment; what it judged as well, the finished map answers in place of the documents.</summary>
    public IReadOnlyList<Finding> Raised
    {
        get
        {
            var built = (Map ?? Findings.None).Select(Said).ToHashSet();
            return [.. Stage, .. (List ?? Findings.None).Where(finding => finding.Refuses || !(built.Contains(Said(finding)) || Met.Contains(Said(finding)))), .. File ?? Findings.None, .. Map ?? Findings.None];
        }
    }

    /// <summary>The report of what was not asked, or null where all was.</summary>
    public Finding? NotAsked
    {
        get
        {
            var open = new (string Of, Findings? Asked)[] { (OfDocuments, List), (OfFile, File), (OfMap, Map) }.Where(moment => moment.Asked is null).Select(moment => moment.Of).ToList();
            return open.Count == 0 ? null : Finding.NotAsked($"the checks of {string.Join(", ", open)} did not answer, and may refuse the map as well", open);
        }
    }

    /// <summary>Every refusal with the report of what was not asked, or null where nothing refuses.</summary>
    public Refusal? Refusal => Raised.Where(finding => finding.Refuses).ToList() is not { Count: > 0 } refusing ? null
        : new Refusal(409, RefusedBy(refusing), NotAsked is { } missing ? [.. refusing, missing] : refusing);

    /// <summary>The rules that refuse among <paramref name="findings"/>, each once, in one phrase.</summary>
    public static string RefusedBy(IEnumerable<Finding> findings) =>
        $"refused by {string.Join("; ", findings.Where(finding => finding.Refuses).Select(finding => finding.Name).Distinct())}";

    private static (string Name, string Subjects) Said(Finding finding) => (finding.Name, string.Join('\n', finding.SubjectIds));
}
