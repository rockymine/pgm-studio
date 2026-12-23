namespace PgmStudio.Pgm.Editing;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Shared accessors for the PGM document dict that the declarative generators all need: get-or-create
/// the <c>regions</c>/<c>filters</c> maps and any top-level list. They live here rather than in each slice
/// generator (Teams/Build/Wool) so the "ensure the container exists, then return it" semantics are stated
/// once.
/// </summary>
internal static class DocAccess
{
    /// <summary>The <c>regions</c> map (id → region dict), created if missing or not a dict.</summary>
    public static Dict Regions(Dict doc) =>
        doc.TryGetValue("regions", out var r) && r is Dict d ? d : (Dict)(doc["regions"] = new Dict());

    /// <summary>The <c>filters</c> map (id → filter dict), created if missing or not a dict.</summary>
    public static Dict Filters(Dict doc) =>
        doc.TryGetValue("filters", out var f) && f is Dict d ? d : (Dict)(doc["filters"] = new Dict());

    /// <summary>The ids of the teams the document declares — each one also a filter, which PGM reads as
    /// matching that team's members.</summary>
    public static HashSet<string> TeamIds(Dict doc) =>
        (doc.GetValueOrDefault("teams") as List<object?> ?? []).OfType<Dict>()
            .Select(team => team.GetValueOrDefault("id") as string).OfType<string>().ToHashSet();

    /// <summary>A spawn's <c>regions</c> entries, each <c>{region, yaw}</c>.</summary>
    public static IEnumerable<Dict> SpawnRegions(Dict? spawn) =>
        (spawn?.GetValueOrDefault("regions") as List<object?> ?? []).OfType<Dict>();

    /// <summary>The id of the region one spawn entry names: the id it states, or the id an inline region carries.</summary>
    public static string SpawnRegionId(Dict entry) => entry.GetValueOrDefault("region") switch
    {
        string id => id,
        Dict inline => inline.GetValueOrDefault("id") as string ?? "",
        _ => "",
    };

    /// <summary>The ids of every region a spawn states.</summary>
    public static IEnumerable<string> SpawnRegionIds(Dict? spawn) =>
        SpawnRegions(spawn).Select(SpawnRegionId).Where(id => id.Length > 0);

    /// <summary>The list an entry holds under a key, empty where it holds none; the entry is left as it is.</summary>
    public static List<object?> ListOf(Dict entry, string key) => entry.GetValueOrDefault(key) as List<object?> ?? [];

    /// <summary>The entry another holds under a key, empty where it holds none; the outer entry is left as it is.</summary>
    public static Dict DictOf(Dict entry, string key) => entry.GetValueOrDefault(key) as Dict ?? [];

    /// <summary>Whether an id is a numbered part of another: that id, a hyphen and digits.</summary>
    public static bool IsNumberedChild(string prefix, string id)
    {
        if (!id.StartsWith($"{prefix}-")) return false;
        var tail = id[(prefix.Length + 1)..];
        return tail.Length > 0 && tail.All(char.IsDigit);
    }

    /// <summary>A top-level list (e.g. <c>kits</c>, <c>spawners</c>), created if missing or not a list.</summary>
    public static List<object?> EnsureList(Dict doc, string key) =>
        doc.TryGetValue(key, out var v) && v is List<object?> l ? l : (List<object?>)(doc[key] = new List<object?>());
}
