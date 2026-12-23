using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>The checked fields of a map document as <c>map.xml</c> is written from it.</summary>
public static class XmlFields
{
    private const string Document = "map";
    private const string Map = "the map";

    /// <summary>The gamemodes; PGM loads no map that names another.</summary>
    public static FieldRow<Dict> Gamemode { get; } =
        new FieldRow<Dict, string?>(Document, "gamemode", "gamemode", ObjectiveRules.UnknownGamemode, Severity.Refusal,
            new WordOf(Gamemodes.KnownIds, Gamemodes.IsKnownId), doc => Entries(doc, "gamemode").OfType<string>()
                .Select(id => new FieldPlace<string?>("gamemode", id, Map, [id])));

    /// <summary>What a map the studio writes has to state before it is played.</summary>
    public static IReadOnlyList<FieldRow<Dict>> Played { get; } =
    [
        Listed("spawns", "spawn", ExportRules.NoSpawn, _ => true),
        Listed("teams", "team to contest its goals", ExportRules.NoTeam,
            HasGoalToReach),
        Shop("shopkeepers[].shop", "shop", doc => Entries(doc, "shopkeepers"), "a shopkeeper",
            doc => Dicts(Entries(doc, "shops")).Select(shop => Text(shop, "id"))),
        Shop("shopkeepers[].region", "region", doc => Entries(doc, "shopkeepers"), "a shopkeeper",
            doc => (doc.GetValueOrDefault("regions") as Dict)?.Keys ?? Enumerable.Empty<string>()),
        Shop("shops[].categories[].icons[].action", "action", doc => Dicts(Entries(doc, "shops"))
            .SelectMany(shop => Dicts(Entries(shop, "categories"))).SelectMany(category => Entries(category, "icons")), "a shop icon", _ => []),
    ];

    /// <summary>The spawn of every team, asked of a document that has a spawn.</summary>
    public static FieldRow<Dict> TeamSpawn { get; } =
        new FieldRow<Dict, object?>(Document, "teams[]", "spawn", ExportRules.TeamWithoutSpawn, Severity.Complaint, new AnyValue(),
            doc =>
            {
                var spawned = Dicts(Entries(doc, "spawns")).Select(spawn => Text(spawn, "team")).ToHashSet(StringComparer.Ordinal);
                return Entries(doc, "spawns").Count == 0 ? [] : Dicts(Entries(doc, "teams")).Select((team, at) => (Id: Text(team, "id"), at)).Where(team => team.Id.Length > 0)
                    .Select(team => new FieldPlace<object?>($"teams[{team.at}]", spawned.Contains(team.Id) ? team.Id : null, $"team '{team.Id}'", [team.Id]));
            }, MustState: true);

    /// <summary>The build ceiling of a map played for a wool, a monument or a core.</summary>
    public static FieldRow<Dict> BuildCeiling { get; } =
        new FieldRow<Dict, object?>(Document, "max_build_height", "build ceiling", EditZoneRules.NoBuildCeiling, Severity.Complaint, new AnyValue(),
            doc => HasGoalToReach(doc) ? [new("max_build_height", doc.GetValueOrDefault("max_build_height"), Map)] : [], MustState: true);

    /// <summary>The includes a map names; the studio holds the body of none.</summary>
    public static FieldRow<IReadOnlyList<string>> Include { get; } =
        new FieldRow<IReadOnlyList<string>, string?>(Document, "include[]", "include", EditRules.UnresolvedInclude, Severity.Complaint,
            new StatedId("studio"), includes => includes.Distinct(StringComparer.Ordinal)
                .Select(id => new FieldPlace<string?>("include", id, Map, [id])));

    private static FieldRow<Dict> Listed(string field, string noun, string rule, Func<Dict, bool> asked) =>
        new FieldRow<Dict, object?>(Document, field, noun, rule, Severity.Refusal, new AnyValue(),
            doc => asked(doc) ? [new(field, Entries(doc, field) is { Count: > 0 } entries ? entries : null, Map)] : [], MustState: true);

    private static FieldRow<Dict> Shop(string field, string noun, Func<Dict, IEnumerable<object?>> holders, string owner, Func<Dict, IEnumerable<string>> ids) =>
        new FieldRow<Dict, string?>(Document, field, noun, ShopRules.ReferenceNotDefined, Severity.Refusal, new StatedId(),
            doc => Dicts(holders(doc)).Select(holder => Text(holder, noun).Trim()).Select(id => new FieldPlace<string?>(field, id, owner, [id])),
            Ids: doc => ids(doc).ToHashSet(StringComparer.Ordinal));

    private static bool HasGoalToReach(Dict doc) =>
        Entries(doc, "wools").Count + Entries(doc, "destroyables").Count + Entries(doc, "cores").Count > 0;

    private static List<object?> Entries(Dict doc, string key) => doc.GetValueOrDefault(key) as List<object?> ?? [];

    private static IEnumerable<Dict> Dicts(IEnumerable<object?> entries) => entries.OfType<Dict>();

    private static string Text(Dict entry, string key) => entry.GetValueOrDefault(key) as string ?? "";
}
