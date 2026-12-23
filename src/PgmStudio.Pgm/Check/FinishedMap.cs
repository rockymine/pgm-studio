using System.Xml.Linq;

namespace PgmStudio.Pgm;

/// <summary>A finished <c>map.xml</c> as PGM reads it on loading: its elements, and what each id in it names.</summary>
public sealed class FinishedMap
{
    private static readonly HashSet<string> RegionTags =
    [
        "point", "block", "cuboid", "rectangle", "cylinder", "circle", "sphere", "union", "negative", "complement",
        "intersect", "mirror", "translate", "half", "above", "below", "everywhere", "nowhere", "empty",
    ];

    private static readonly string[] BuiltInRegions = ["everywhere", "nowhere"];

    private static readonly string[] BuiltInFilters =
    [
        "always", "never", "observing", "participating", "alive", "dead", "match-idle", "match-starting",
        "match-running", "match-finished", "match-started", "void", "crouching", "walking", "sprinting", "grounded",
        "flying", "can-fly", "gliding", "riptiding",
    ];

    /// <summary>The map read from its XML text.</summary>
    public FinishedMap(string xml) : this(XElement.Parse(xml)) { }

    private FinishedMap(XElement root)
    {
        Root = root;
        Regions = root.Descendants().Where(IsRegion).ToList();
        var named = Regions.Where(region => Id(region).Length > 0).ToLookup(Id);
        _regions = named.ToDictionary(same => same.Key, same => same.First());
        Teams = Ids("teams/team");
        Kits = [.. root.Descendants("kit").Where(kit => !IsReference(kit)).Select(Id).Where(id => id.Length > 0)];
        Modes = Ids("modes/mode");
        Posts = [.. root.Elements("flags").Descendants("post").Select(Id).Where(id => id.Length > 0)];
        Flags = Ids("flags/flag");
        RegionIds = [.. _regions.Keys, .. BuiltInRegions];
        FilterIds =
        [
            .. BuiltInFilters, .. RegionIds, .. Teams,
            .. root.Elements("filters").Descendants().Where(filter => !IsReference(filter)).Select(Id).Where(id => id.Length > 0),
        ];
    }

    private readonly Dictionary<string, XElement> _regions;

    /// <summary>The <c>map</c> element.</summary>
    public XElement Root { get; }

    /// <summary>Whether the map names an include, whose ids this document does not hold.</summary>
    public bool HasIncludes => Root.Elements("include").Any();

    /// <summary>Every region the map states, wherever it is written.</summary>
    public IReadOnlyList<XElement> Regions { get; }

    /// <summary>The ids of the teams.</summary>
    public HashSet<string> Teams { get; }

    /// <summary>The ids of the kits.</summary>
    public HashSet<string> Kits { get; }

    /// <summary>The ids of the modes.</summary>
    public HashSet<string> Modes { get; }

    /// <summary>The ids of the flag posts.</summary>
    public HashSet<string> Posts { get; }

    /// <summary>The ids of the flags.</summary>
    public HashSet<string> Flags { get; }

    /// <summary>The ids that name a region, PGM's own among them.</summary>
    public HashSet<string> RegionIds { get; }

    /// <summary>The ids that name a filter: filters, regions, teams and PGM's own.</summary>
    public HashSet<string> FilterIds { get; }

    /// <summary>The elements at a path from the root, or of a tag anywhere in a part after <c>//</c>.</summary>
    public IEnumerable<XElement> At(string path) =>
        path.StartsWith("//", StringComparison.Ordinal)
            ? Root.Elements().Where(part => part.Name.LocalName != "teams").Descendants(path[2..])
            : path.Split('/').Aggregate<string, IEnumerable<XElement>>([Root], (parents, tag) => parents.Elements(tag));

    /// <summary>The region a reference stands for, or null where the map does not state it.</summary>
    public XElement? Region(string id) => _regions.GetValueOrDefault(id);

    /// <summary>Whether an element is a region stated in place.</summary>
    public static bool IsRegion(XElement element) => RegionTags.Contains(element.Name.LocalName);

    /// <summary>Whether an element only names what another one states, as <c>region id="…"</c> does.</summary>
    public static bool IsReference(XElement element) => element.Name.LocalName switch
    {
        "region" or "filter" or "kit" or "action" => !element.HasElements && element.Attributes().All(a => a.Name.LocalName is "id" or "yaw"),
        "team" => element.Parent?.Name.LocalName != "teams" && Xml.Text(element).Trim() == Id(element),
        _ => false,
    };

    /// <summary>The id an element states, or an empty text.</summary>
    public static string Id(XElement element) => Xml.Get(element, "id");

    /// <summary>An element in words, by its id, its name or its place among its kind.</summary>
    public static string InWords(XElement element)
    {
        var tag = element.Name.LocalName;
        string Of(string name) => Xml.Get(element, name);
        if (tag == "wool") return $"the {Of("color")} wool of team '{Of("team")}'";
        var called = Of("id") is { Length: > 0 } id ? id : Of("name") is { Length: > 0 } name ? name : tag == "team" ? Xml.Text(element).Trim() : "";
        if (called.Length > 0) return $"the {tag} '{called}'";
        if (element.Parent is not { Parent: not null } parent) return $"the {tag}";
        var same = parent.Elements(tag).ToList();
        return same.Count > 1 ? $"{tag} {same.IndexOf(element) + 1} in {InWords(parent)}" : $"the {tag} in {InWords(parent)}";
    }

    private HashSet<string> Ids(string path) => [.. At(path).Select(Id).Where(id => id.Length > 0)];
}
