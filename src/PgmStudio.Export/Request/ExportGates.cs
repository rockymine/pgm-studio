using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>What the gates of an export answered, station by station.</summary>
/// <param name="stations">Every station the export asks.</param>
public sealed class ExportGates(params CheckStation[] stations)
{
    /// <summary>The gate a drawn board is refused under.</summary>
    public const string Play = "the board is not playable as drawn";

    /// <summary>What everything else the stored documents say is listed under; it refuses no export.</summary>
    public const string Documents = "the stored documents";

    private readonly List<(string Gate, Findings Findings)> each = [];

    private readonly List<CheckStation> open = [.. stations];

    /// <summary>Every gate asked and what it raised, in the order they were asked.</summary>
    public IReadOnlyList<(string Gate, Findings Findings)> Each => each;

    /// <summary>What the build said while it ran; it refuses no export.</summary>
    public IReadOnlyList<Finding> Build { get; internal set; } = [];

    /// <summary>What the build said, then every finding the gates raised in the order they were asked.</summary>
    public IReadOnlyList<Finding> Raised => [.. Build, .. each.SelectMany(entry => entry.Findings)];

    /// <summary>The walk over the built world, or null where the gates ended before it.</summary>
    public MapWalk? Walk { get; internal set; }

    /// <summary>The report of the stations that did not answer, or null where all did.</summary>
    public Finding? NotAsked => open.Count == 0 ? null : Finding.NotAsked(
        $"the checks of {string.Join(", ", open.Select(Read))} did not answer, and may refuse the map as well", open.Select(Read));

    /// <summary>The refusal of every gate that refuses, with the stations that did not answer, or null where none refuses.</summary>
    public Refusal? Refusal => Checks.Refused(each) is not { } refusal ? null
        : NotAsked is { } missing ? refusal with { Findings = [.. refusal.Findings, missing] } : refusal;

    /// <summary>Takes what every gate of <paramref name="station"/> answered.</summary>
    public void Asked(CheckStation station, IReadOnlyList<(string Gate, Findings Findings)> answered)
    {
        each.AddRange(answered);
        open.Remove(station);
    }

    /// <summary>Takes what <paramref name="station"/> answered, each refusing rule its own gate.</summary>
    public void Asked(CheckStation station, Findings answered) =>
        Asked(station, [.. answered.GroupBy(finding => finding.Name).Select(rule => (rule.Key, new Findings([.. rule])))]);

    /// <summary>Takes what the walk answered, and drops what the documents said of the same subject by the same rule.</summary>
    public void Walked(IReadOnlyList<(string Gate, Findings Findings)> answered)
    {
        var named = answered.SelectMany(entry => entry.Findings).Select(Said).ToHashSet();
        for (var index = 0; index < each.Count; index++)
            if (each[index] is (Play or Documents, var drawn))
                each[index] = (each[index].Gate, new([.. drawn.Where(finding => finding.Refuses || !named.Contains(Said(finding)))]));
        Asked(CheckStation.Walk, answered);
    }

    private static (string Name, string Subjects) Said(Finding finding) => (finding.Name, string.Join('\n', finding.SubjectIds));

    private static string Read(CheckStation station) => station switch
    {
        CheckStation.Document => Documents,
        CheckStation.Xml => "the map file",
        _ => "the walk",
    };
}
