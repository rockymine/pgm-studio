using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PgmStudio.Build.Paint;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Export.Authors;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>A refinement with its library names resolved: the document the apply reads, every name replaced by a
/// copy of the row it names with the fields stated beside it laid over; the document the map keeps, each name
/// recorded with the row it resolved to and a hash of what was copied; the rows the refinement's themes and biome
/// were copied from; and a finding for every name that names no single row.</summary>
public sealed record LibraryResolved(
    string Applied, string Kept, IReadOnlyDictionary<string, long> ThemeRows, long? BiomeRow, Findings Findings);

/// <summary>A refinement's library names, each resolved at apply into a copy of the row its position names, kept with that row and a hash.</summary>
public sealed partial class LibraryNames(
    ThemeStore styles, HouseStore houses, RecipeStore pieces,
    LoadoutStore loadouts, KitStore kits)
{
    public const string Material = "material", Theme = "theme", HouseForm = "house form", HousePaint = "house paint", Tree = "tree",
        Boulder = "boulder", House = "house", Biome = "biome", Loadout = "loadout", Kit = "kit";

    /// <summary>The refinement's members a library name may stand in.</summary>
    private static readonly string[] Members =
        ["materials", "themes", "roomStyles", "dressing", "paint", "biome", "loadouts", "kits", "addShapes", "addLayers", "shapePropsById", "shapePropsByHeight"];


    public async Task<LibraryResolved> ResolveAsync(string refinementJson, CancellationToken ct)
    {
        var applied = JsonNode.Parse(refinementJson) as JsonObject ?? [];
        var kept = applied.DeepClone().AsObject();
        var resolution = new Resolution();
        foreach (var member in Members)
            if (applied[member] is { } node)
                await WalkAsync(node, member, kept[member]!, replacement => applied[member] = replacement, resolution, ct);
        if (applied["dressing"] is JsonObject dressing) Filed(dressing, resolution.Copied);
        return new(applied.ToJsonString(), kept.ToJsonString(), resolution.ThemeRows, resolution.BiomeRow,
            new Findings(resolution.Findings));
    }

    /// <summary>The layout a refinement built, with where its copies came from recorded where a board records it:
    /// a theme the refinement names from the library under <c>themeSources</c>, and a biome under
    /// <c>biomeSource</c>. A refinement stating its themes or its biome states the whole of them, so the records
    /// are replaced with them.</summary>
    public static string Recorded(string layoutJson, LibraryResolved named)
    {
        if (JsonNode.Parse(layoutJson) is not JsonObject layout
            || JsonNode.Parse(named.Applied) is not JsonObject refinement) return layoutJson;
        if (refinement.ContainsKey("themes"))
        {
            if (named.ThemeRows.Count > 0)
                layout["themeSources"] = new JsonObject(named.ThemeRows.Select(pair =>
                    KeyValuePair.Create(pair.Key, (JsonNode?)JsonValue.Create(pair.Value))));
            else layout.Remove("themeSources");
        }
        if (refinement.ContainsKey("biome"))
        {
            if (named.BiomeRow is { } row) layout["biomeSource"] = row;
            else layout.Remove("biomeSource");
        }
        return layout.ToJsonString();
    }

    /// <summary>The names a map's kept refinement holds whose row has moved on since the source was applied: the
    /// row composes to something other than what was copied, or is gone.</summary>
    public async Task<IReadOnlyList<LibraryBehindDto>> BehindAsync(string? keptJson, CancellationToken ct)
    {
        var behind = new List<LibraryBehindDto>();
        if (string.IsNullOrWhiteSpace(keptJson) || JsonNode.Parse(keptJson) is not JsonObject kept) return behind;
        foreach (var member in Members)
            if (kept[member] is { } node)
                foreach (var (path, named) in Named(node, member))
                {
                    if (named[StatedName.RowKey] is not JsonValue row || !row.TryGetValue<long>(out var id)) continue;
                    var kind = KindAt(path, named);
                    var now = await CopyAsync(kind, id, ct);
                    var hash = named[StatedName.HashKey]?.GetValue<string>();
                    if (now is null || Hashed(now.Value.Json) != hash)
                        behind.Add(new LibraryBehindDto(path, kind, id, now?.Name, Gone: now is null));
                }
        return behind;
    }

    private sealed class Resolution
    {
        public readonly Dictionary<string, long> ThemeRows = new(StringComparer.Ordinal);
        public long? BiomeRow;
        public readonly List<Finding> Findings = [];
        public readonly HashSet<string> Copied = new(StringComparer.Ordinal);
    }

    private static void Filed(JsonObject dressing, IReadOnlySet<string> copied)
    {
        var filing = new DressingJson.Filing(dressing);
        List<(int At, JsonObject Piece)> houses = [.. (dressing["pieces"] as JsonArray ?? []).Index()
            .Where(piece => piece.Item is JsonObject house && house["kind"].Word() == PieceKinds.House)
            .Select(piece => (piece.Index, piece.Item!.AsObject()))];
        foreach (var (at, house) in houses)
            if (copied.Contains($"dressing.pieces[{at}].recipe") && house["recipe"] is JsonObject shell)
                house["recipe"] = filing.Form(shell);
        foreach (var (at, house) in houses)
            if (copied.Contains($"dressing.pieces[{at}].paint") && house["paint"] is JsonArray rules)
                house["paint"] = filing.Paint(rules, house["recipe"].Word());
    }

    // Pre-order: a name's copy is laid over with what was stated beside it, and a name inside that — a material
    // stated in a theme's override — is resolved in turn.
    private async Task WalkAsync(
        JsonNode node, string path, JsonNode kept, Action<JsonNode> replace, Resolution resolution, CancellationToken ct)
    {
        if (node is JsonObject stated && stated[StatedName.LibraryKey] is JsonValue name)
        {
            var kind = KindAt(path, stated);
            if (kind == HouseForm && (stated.ContainsKey("kind") || stated.ContainsKey("shell")))
            {
                resolution.Findings.Add(new Finding(RequestRules.Unreadable,
                    $"`{path}` wraps its form in `kind` and `shell` as a `dressing.recipes` recipe does, and here the fields of the form stand beside `library`",
                    Field: $"refinement.{path}"));
                return;
            }
            if (RoomPair().IsMatch(path))
            {
                resolution.Findings.Add(new Finding(RequestRules.Unreadable,
                    $"`{path}` names one library entry, and a room is a `style` and a `paint`, each with a `library` of its own",
                    Field: $"refinement.{path}"));
                return;
            }
            var found = await FindAsync(kind, name, path, resolution, ct);
            if (found is not { } copy) return;
            var beside = new JsonObject();
            foreach (var (key, value) in stated)
                if (key is not (StatedName.LibraryKey or StatedName.RowKey or StatedName.HashKey) && !(kind == Tree && key == "kind"))
                    beside[key] = value?.DeepClone();
            var merged = beside.Count == 0 ? JsonNode.Parse(copy.Json)! : Refinement.LaidOver(JsonNode.Parse(copy.Json), beside)!;
            replace(merged);
            resolution.Copied.Add(path);
            if (kept is JsonObject record)
            {
                record[StatedName.RowKey] = copy.Id;
                record[StatedName.HashKey] = Hashed(copy.Json);
            }
            if (path.StartsWith("themes.", StringComparison.Ordinal) && path.Count(c => c == '.') == 1)
                resolution.ThemeRows[path["themes.".Length..]] = copy.Id;
            if (path == "biome") resolution.BiomeRow = copy.Id;
            node = merged;
        }

        switch (node)
        {
            case JsonObject members:
                foreach (var key in members.Select(pair => pair.Key).ToList())
                    if (members[key] is { } child && kept[key] is { } keptChild)
                        await WalkAsync(child, $"{path}.{key}", keptChild, replacement => members[key] = replacement,
                            resolution, ct);
                break;
            case JsonArray items:
                for (var at = 0; at < items.Count; at++)
                {
                    var index = at;
                    if (items[index] is { } child && kept is JsonArray keptItems && index < keptItems.Count
                        && keptItems[index] is { } keptChild)
                        await WalkAsync(child, $"{path}[{index}]", keptChild, replacement => items[index] = replacement,
                            resolution, ct);
                }
                break;
        }
    }

    private static IEnumerable<(string Path, JsonObject Named)> Named(JsonNode node, string path)
    {
        if (node is JsonObject named && named[StatedName.LibraryKey] is not null) yield return (path, named);
        switch (node)
        {
            case JsonObject members:
                foreach (var (key, child) in members)
                    if (child is not null)
                        foreach (var found in Named(child, $"{path}.{key}")) yield return found;
                break;
            case JsonArray items:
                for (var at = 0; at < items.Count; at++)
                    if (items[at] is { } child)
                        foreach (var found in Named(child, $"{path}[{at}]")) yield return found;
                break;
        }
    }

    // What a name stands for is decided by where it stands.
    private static string KindAt(string path, JsonObject stated)
    {
        var depth = path.Count(c => c == '.');
        if (path.StartsWith("themes.", StringComparison.Ordinal) && depth == 1) return Theme;
        if (FormPlace().IsMatch(path)) return HouseForm;
        if (PaintPlace().IsMatch(path)) return HousePaint;
        if (path == "biome" || RuleBiome().IsMatch(path)) return Biome;
        if (path.StartsWith("loadouts.", StringComparison.Ordinal) && depth == 1) return Loadout;
        if (path.StartsWith("kits[", StringComparison.Ordinal) && depth == 0) return Kit;
        if (path.StartsWith("dressing.recipes.", StringComparison.Ordinal) && depth == 2)
            return stated["kind"]?.GetValue<string>() switch
            {
                "boulder" => Boulder,
                "house" => House,
                _ => Tree,
            };
        return Material;
    }

    private readonly record struct Copy(long Id, string Name, string Json);

    private async Task<Copy?> FindAsync(string kind, JsonValue name, string path, Resolution resolution, CancellationToken ct)
    {
        var rows = await RowsAsync(kind, ct);
        var match = name.TryGetValue<long>(out var id) ? rows.FirstOrDefault(row => row.Id == id)
            : name.TryGetValue<string>(out var called)
                ? rows.FirstOrDefault(row => string.Equals(row.Name, called, StringComparison.OrdinalIgnoreCase))
            : default;
        if (match.Name is not null) return await CopyAsync(kind, match.Id, ct);

        var stated = name.TryGetValue<string>(out var text) ? text : null;
        var edit = stated is not null && Nearest(rows.Select(row => row.Name), stated) is { } nearest
            ? DocumentEdit.Of(DocumentNames.Refinement, $"{path}.library", DocumentEdit.Set, nearest, $"set `{path}.library` to '{nearest}'")
            : null;
        resolution.Findings.AddRange(FieldCheck.Of(RefinementFields.Named, new NamedId(
                RefinementFields.Library, $"refinement.{path}.library", $"`{path}`", stated ?? name.ToJsonString(), [.. rows.Select(row => row.Name)]))
            .Select(finding => finding with { Suggestions = edit is null ? null : [edit] }));
        return null;
    }

    /// <summary>The entry whose name shares the longest beginning with <paramref name="stated"/>, case aside,
    /// where that beginning is at least half of what was stated; null where none comes that close.</summary>
    private static string? Nearest(IEnumerable<string> names, string stated) =>
        names.Select(name => (Name: name, Shared: name.Zip(stated)
                .TakeWhile(pair => char.ToLowerInvariant(pair.First) == char.ToLowerInvariant(pair.Second)).Count()))
            .Where(candidate => candidate.Shared * 2 >= stated.Length && candidate.Shared > 0)
            .OrderByDescending(candidate => candidate.Shared).ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
            .Select(candidate => candidate.Name).FirstOrDefault();

    private async Task<List<(long Id, string Name)>> RowsAsync(string kind, CancellationToken ct) => kind switch
    {
        Material => [.. (await styles.ListStylesAsync(ct: ct)).Select(row => (row.Id, row.Name))],
        Theme => [.. (await styles.ListThemesAsync(ct)).Select(row => (row.Id, row.Name))],
        HouseForm or House => [.. (await houses.ListStylesAsync(ct)).Select(row => (row.Id, row.Name))],
        HousePaint => [.. (await houses.ListPaintsAsync(ct)).Select(row => (row.Id, row.Name))],
        Tree => [.. (await pieces.ListTreesAsync(ct)).Select(row => (row.Id, row.Name))],
        Boulder => [.. (await pieces.ListBouldersAsync(ct)).Select(row => (row.Id, row.Name))],
        Loadout => [.. (await loadouts.ListAsync(ct)).Select(row => (row.Id, row.Name))],
        Kit => [.. (await kits.ListAsync(ct)).Select(row => (row.Id, row.Name))],
        _ => [.. (await styles.ListBiomesAsync(ct: ct)).Select(row => (row.Id, row.Name))],
    };

    // The row as a board holds a copy of it.
    private async Task<Copy?> CopyAsync(string kind, long id, CancellationToken ct)
    {
        switch (kind)
        {
            case Material:
                return await styles.GetStyleAsync(id, ct) is { } style ? new Copy(id, style.Name, style.Params) : null;
            case Theme:
                return await styles.GetThemeAsync(id, ct) is { } theme ? new Copy(id, theme.Name, TerrainThemeJson.Serialize(ThemeLibrary.ThemeOf(theme))) : null;
            case HouseForm or House:
                return await houses.GetStyleAsync(id, ct) is not { } form ? null
                    : new Copy(id, form.Name, kind == House ? DressingJson.SerializeStyle(new HouseStyleRef { Shell = HouseLibrary.StyleOf(form) }) : form.Form);
            case HousePaint:
                return await houses.GetPaintAsync(id, ct) is { } paint ? new Copy(id, paint.Name, paint.Rules) : null;
            case Tree:
                return await pieces.GetTreeAsync(id, ct) is { } tree
                    ? new Copy(id, tree.Name, DressingJson.SerializeStyle(RecipeLibrary.TreeOf(tree))) : null;
            case Boulder:
                return await pieces.GetBoulderAsync(id, ct) is { } boulder
                    ? new Copy(id, boulder.Name, DressingJson.SerializeStyle(RecipeLibrary.BoulderOf(boulder))) : null;
            case Loadout:
                return await loadouts.GetAsync(id, ct) is { } loadout ? new Copy(id, loadout.Name, loadout.Items) : null;
            case Kit:
                return await kits.GetAsync(id, ct) is { } saved ? new Copy(id, saved.Name, saved.Kit) : null;
            default:
                return await styles.GetBiomeAsync(id, ct) is { } biome ? new Copy(id, biome.Name, biome.Params) : null;
        }
    }

    [GeneratedRegex(@"^(dressing\.pieces\[\d+\]\.recipe|roomStyles\.[^.]+\.style)$")]
    private static partial Regex FormPlace();

    [GeneratedRegex(@"^(dressing\.paints\.[^.]+|(dressing\.pieces\[\d+\]|roomStyles\.[^.]+)\.paint)$")]
    private static partial Regex PaintPlace();

    [GeneratedRegex(@"^roomStyles\.[^.]+$")]
    private static partial Regex RoomPair();

    [GeneratedRegex(@"^paint\[\d+\]\.biome$")]
    private static partial Regex RuleBiome();

    private static string Hashed(string json) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16];
}
