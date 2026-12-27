using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The paint of a layout with the ids of the map's places.</summary>
/// <param name="Layout">The layout that states the paint rules.</param>
/// <param name="Places">The ids the places document states.</param>
public sealed record PlacedPaint(SketchLayout Layout, IReadOnlyCollection<string> Places);

/// <summary>One mask of a list, with where it stands and what it belongs to.</summary>
internal sealed record StatedMask(PaintMaskJson Mask, string Where, string Named, IReadOnlyList<string> Subjects);

/// <summary>The checked fields of the paint rules of a layout.</summary>
public static class PaintRuleFields
{
    private const string Layout = "layout";
    private const string Masks = "paint[].masks[]";
    private const int FarthestAcross = 8, FarthestOver = 16, FarthestUpright = 16;

    private static readonly string[] Span = ["from", "to"];

    private static readonly IReadOnlyDictionary<string, string[]> ByKind = new Dictionary<string, string[]>
    {
        [MaskKinds.Depth] = Span,
        [MaskKinds.Height] = Span,
        [MaskKinds.Slope] = Span,
        [MaskKinds.Blocks] = ["blocks", "groups", "of", "parts", "side", "within", "not"],
        [MaskKinds.Cell] = [.. Span, "seed", "cellSize", "jitter", "warp", "rise"],
        [MaskKinds.Voronoi] = [.. Span, "seed", "cellSize", "rise"],
        [MaskKinds.Noise] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Turbulence] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Electric] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Checker] = [.. Span, "cellSize"],
        [MaskKinds.Stripes] = [.. Span, "cellSize", "angle"],
    };

    private static readonly IReadOnlyDictionary<string, PropertyInfo> OfOutline = typeof(StatedOutline).GetProperties()
        .Where(property => property.Name != nameof(StatedOutline.Type) && property.GetCustomAttribute<JsonPropertyNameAttribute>() is not null)
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    private static readonly IReadOnlyDictionary<string, PropertyInfo> Own = typeof(PaintMaskJson).GetProperties()
        .Where(property => property.Name != nameof(PaintMaskJson.Kind))
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    /// <summary>The fields a mask of a kind reads, beside the kind itself.</summary>
    public static IReadOnlyList<string> ReadBy(string kind) => ByKind[kind];

    /// <summary>The fields a layout answers for without its places.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        .. OutlineFields.Rows<SketchLayout>(
            new OutlineUse(Layout, "paint[].outline", OutlineKinds.Painted, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint, [OutlineKinds.Polygon],
                [.. OutlineReader.LineEndsNamed.Keys], [OutlineKinds.Polyline]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of: null or "" })
                .Select(entry => new OutlineAt(entry.Rule.Outline!, $"paint[{entry.At}].outline", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))),
        new FieldRow<SketchLayout, string?>(Layout, "paint[].outline", "field", RequestRules.Unread, Severity.Complaint, new WordOf(["of"]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 }).SelectMany(entry => Drawn(entry.Rule.Outline!)
                .Select(field => new FieldPlace<string?>($"paint[{entry.At}].outline.{field}", field, $"the outline of paint rule '{entry.Rule.Id}'", [entry.Rule.Id])))),
        Said("label", RequestRules.Unreadable, Severity.Refusal, new WordOf(PaintLabels.All), rule => rule.Label),
        Said("material", RequestRules.Unreadable, Severity.Refusal, new TextThat("a `material` or a `biome`: a rule that states neither does nothing", _ => false),
            rule => rule is { Off: false, Material: null, Biome: null } ? "none" : null),
        Said("keepClear", RequestRules.Unread, Severity.Complaint, new TextThat("the ground of an `outline`", _ => false),
            rule => rule is { KeepClear: true, Outline: null } ? "true" : null),
        Said("biome", RequestRules.Unread, Severity.Complaint, new TextThat("left out: a house or a hall takes no biome of its own, so name its ground with an `outline`", _ => false),
            rule => rule.Biome is null ? null : "biome", layout => Houses(layout).Union(Halls(layout)).ToHashSet()),
        Said("label", RequestRules.Unread, Severity.Complaint, new TextThat("a rule with a `material`: a rule that only states a biome lays no ground to use", _ => false),
            rule => rule is { Material: null, Biome: not null } ? rule.Label : null),
        .. MaskRows(Masks, Of, standing: false),
        .. OfHouseRules(),
    ];

    /// <summary>The fields of a list of masks, each held where <paramref name="of"/> finds it.</summary>
    /// <param name="path">The path of the masks in the layout.</param>
    /// <param name="of">How a mask is found.</param>
    /// <param name="standing">Whether the masks are asked where a thing stands.</param>
    internal static IEnumerable<FieldRow<SketchLayout>> MaskRows(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, bool standing) =>
    [
        WordAt(path, of, "kind", "kind", MaskKinds.All, mask => mask.Kind, mustState: true),
        .. ByKind.GroupBy(kind => string.Join(' ', kind.Value), kind => kind.Key).Select(kinds => new FieldRow<SketchLayout, string?>(Layout, path, "field", RequestRules.Unread, Severity.Complaint,
            new WordOf(ByKind[kinds.First()]), layout => Stated(of(layout)).Where(entry => kinds.Contains(entry.Mask.Kind)).SelectMany(entry => Own.Where(field => field.Value.GetValue(entry.Mask) is not (null or false))
                .Select(field => new FieldPlace<string?>($"{entry.Where}.{field.Key}", field.Key, $"the {entry.Mask.Kind} mask of {entry.Named}", entry.Subjects))))),
        WordAt(path, of, "side", "side", MaskSides.All, mask => mask.Side),
        NullMasksAt(path, of),
        NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new WordOf(StampParts.OfHouse),
            (layout, mask) => mask.Of is { } id && Houses(layout).Contains(id) ? mask.Parts?.Select(part => part ?? "null") ?? [] : []),
        NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new WordOf(Enclosure.PaintedParts),
            (layout, mask) => mask.Of is { } id && Halls(layout).Contains(id) ? mask.Parts?.Select(part => part ?? "null") ?? [] : []),
        NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new TextThat("left out: only a house or a hall has parts", _ => false),
            (layout, mask) => mask.Parts is not null && (mask.Of is not { } id || !Houses(layout).Contains(id) && !Halls(layout).Contains(id)) ? ["parts"] : []),
        NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new TextThat("at least one part, or left out for all of it", _ => false),
            (_, mask) => mask.Parts is { Count: 0 } ? ["[]"] : []),
        NamesAt(path, of, "blocks", "block", SketchRules.NamesNothing, new TextThat("a block name of GET /api/blocks", name => PaintRuleReader.BlocksNamed(name).Count > 0),
            (_, mask) => mask.Blocks ?? []),
        NamesAt(path, of, "groups", "block group", SketchRules.NamesNothing, new WordOf([.. BlockGroups.All.Select(group => group.Name)]), (_, mask) => mask.Groups ?? []),
        NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat("a place read `across`, as `side: across`", _ => false),
            (_, mask) => mask.Of is { } word && mask.Side != MaskSides.Across && ThingWords.PaintedPlace(word) ? [word] : []),
        .. standing
            ? (FieldRow<SketchLayout>[])[NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new StatedId(),
                (layout, mask) => mask.Of is { } id && !ThingWords.Listed(id) && id != ThingWords.OtherPieces ? [id] : [], StandingIds)]
            :
            [
                NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new TextThat("a ground shape, a modifier, a fluid or a house built from a style: trees and things are no ground", _ => false),
                    (layout, mask) => mask.Of is { } id && !IsWord(mask) && Later(layout).Contains(id) ? [id] : []),
                NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat("a ground or fluid kind, `house` or `enclosure`: it stands after the ground is painted", _ => false),
                    (_, mask) => mask.Of is { } word && IsWord(mask) && Array.IndexOf(ThingWords.Painted, word) < 0 && !ThingWords.PaintedPlace(word) ? [word] : []),
                NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat("one house or hall by its id: a rule with no `side` paints the thing it names", _ => false),
                    (_, mask) => mask.Of is PieceKinds.House or PieceKinds.Enclosure && mask.Side is null or MaskSides.At ? [mask.Of] : []),
                NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new StatedId(),
                    (layout, mask) => mask.Of is { } id && !IsWord(mask) && !Later(layout).Contains(id) ? [id] : [], layout => Sought(layout).ToHashSet(StringComparer.Ordinal)),
                NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new OwnId(), (_, mask) => [IsWord(mask) ? null : mask.Of], layout => [.. Sought(layout)]),
                new FieldRow<SketchLayout, string?>(Layout, $"{path}.of", "id", SketchRules.NamesNothing, Severity.Complaint, new TextThat("renamed: `of` reads this word as the kind or the place, never as the id", _ => false),
                    layout => Stated(of(layout)).Where(entry => IsWord(entry.Mask) && Sought(layout).Contains(entry.Mask.Of!))
                        .Select(entry => new FieldPlace<string?>($"{entry.Where}.of", entry.Mask.Of, entry.Named, entry.Subjects))),
            ],
        NamesAt(path, of, "side", "side", RequestRules.Unreadable, new TextThat("another side: `across` looks for a thing named in `of` and takes no blocks, as `of: fluid` for water", _ => false),
            (_, mask) => mask.Side == MaskSides.Across && (mask.Blocks is { Count: > 0 } || mask.Groups is { Count: > 0 }) ? [mask.Side] : []),
        NumberAt(path, of, "", "names", new NumberIn("names", Least: 1),
            mask => mask.Kind == MaskKinds.Blocks ? (mask.Of is { Length: > 0 } ? 1 : 0) + (mask.Blocks?.Count ?? 0) + (mask.Groups?.Count ?? 0) : null,
            "a `blocks` mask names `blocks`, `groups` or an id in `of`"),
        NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestAcross), mask => mask.Side is MaskSides.Beside or MaskSides.Around ? mask.Within : null),
        NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 0, Most: FarthestOver), mask => mask.Side == MaskSides.Across ? mask.Within : null),
        NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestUpright), mask => MaskSides.Upright.Contains(mask.Side) ? mask.Within : null),
        new FieldRow<SketchLayout, string?>(Layout, $"{path}.within", "distance", RequestRules.Unread, Severity.Complaint, new TextThat("the farthest block on a `side`", _ => false),
            layout => Stated(of(layout)).Where(entry => entry.Mask is { Kind: MaskKinds.Blocks, Within: not null, Side: null or MaskSides.At })
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.within", $"{entry.Mask.Within}", $"a mask of {entry.Named}", entry.Subjects))),
        .. new (string Field, Func<PaintMaskJson, double?> Read)[] { ("from", mask => mask.From), ("to", mask => mask.To) }.SelectMany(bound => new[]
        {
            NumberAt(path, of, bound.Field, "course", new NumberIn("", Least: 1), mask => mask.Kind == MaskKinds.Depth ? bound.Read(mask) : null, "a depth counts from the top block, which is 1"),
            NumberAt(path, of, bound.Field, "value", new NumberIn("", Least: 0, Most: 1), mask => mask.Kind == MaskKinds.Cell || MaskKinds.Noises.Contains(mask.Kind) || MaskKinds.Grids.Contains(mask.Kind) ? bound.Read(mask) : null),
        }),
        NumberAt(path, of, "to", "span", new NumberIn("", Least: 0), mask => mask.To - mask.From, "`to` is not less than `from`"),
        NumberAt(path, of, "cellSize", "cell size", new NumberIn("blocks", Least: 1), mask => MaskKinds.Cells.Contains(mask.Kind) || MaskKinds.Grids.Contains(mask.Kind) ? mask.CellSize ?? 0 : null),
        NumberAt(path, of, "scale", "scale", new NumberIn("blocks", Least: TerrainThemeRules.BrushFloor), mask => MaskKinds.Noises.Contains(mask.Kind) ? mask.Scale ?? 0 : null),
        NumberAt(path, of, "octaves", "octaves", new NumberIn("octaves", Least: 1, Most: 8), mask => mask.Octaves),
        NumberAt(path, of, "jitter", "jitter", new NumberIn("", Least: 0, Most: 100), mask => mask.Jitter),
        NumberAt(path, of, "warp", "warp", new NumberIn("blocks", Least: 0), mask => mask.Warp),
        NumberAt(path, of, "rise", "rise", new NumberIn("blocks", Least: 0), mask => mask.Rise),
    ];

    /// <summary>What an outline of a paint rule is <c>of</c>, for which the places have to be known.</summary>
    public static IReadOnlyList<FieldRow<PlacedPaint>> Held { get; } =
    [
        new FieldRow<PlacedPaint, double?>(Layout, "paint[].outline", "outlines", TerrainThemeRules.HeldToNothing, Severity.Complaint, new NumberIn("outlines", Most: 1),
            paint => Outlines(paint, "", outline => (double?)(outline.Type.Length > 0 ? 2 : 1)), Reason: "an outline is drawn, or it is `of` a modifier or a place"),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].outline.of", "id", TerrainThemeRules.HeldToNothing, Severity.Complaint, new StatedId("map"),
            paint => Outlines(paint, ".of", outline => outline.Of), Ids: paint => Outlined(paint).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].outline.of", "id", TerrainThemeRules.HeldToNothing, Severity.Complaint, new OwnId(),
            paint => Outlines(paint, ".of", outline => outline.Of), Ids: paint => [.. Outlined(paint)]),
    ];

    private static IEnumerable<string> Drawn(StatedOutline outline) =>
        OfOutline.Where(field => field.Value.GetValue(outline) is not null).Select(field => field.Key);

    private static IEnumerable<(PaintRuleJson Rule, int At)> Rules(SketchLayout layout) =>
        (layout.Paint ?? []).Select((rule, at) => (rule, at)).Where(entry => entry.rule is not null);

    private static IEnumerable<StatedMask> Stated(IEnumerable<StatedMask> masks) => masks.Where(entry => entry.Mask is not null);

    private static HashSet<string> StandingIds(SketchLayout layout) =>
        [.. Sought(layout), .. Later(layout), .. PropIds(layout, fluids: false), .. LayoutFields.StyleNames(layout)];

    private static IEnumerable<StatedMask> Of(SketchLayout layout) =>
        Rules(layout).SelectMany(entry => (entry.Rule.Masks ?? []).Select((mask, at) => (mask, at)).Select(stated => new StatedMask(stated.mask!, $"paint[{entry.At}].masks[{stated.at}]", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));

    private static FieldRow<SketchLayout> Said(string field, string rule, Severity verdict, FieldTakes<string?> takes, Func<PaintRuleJson, string?> read,
        Func<SketchLayout, IReadOnlySet<string>>? named = null) =>
        new FieldRow<SketchLayout, string?>(Layout, $"paint[].{field}", field.Split('.')[^1], rule, verdict, takes,
            layout =>
            {
                var things = named?.Invoke(layout);
                return Rules(layout).Where(entry => things is null || PaintedHouse(entry.Rule, things) is not null || PaintedHall(entry.Rule, things) is not null)
                    .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].{field}", read(entry.Rule), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));
            });

    private static FieldRow<SketchLayout> WordAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, string[] words, Func<PaintMaskJson, string?> read, bool mustState = false) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{path}.{field}", noun, RequestRules.Unreadable, Severity.Refusal, new WordOf(words),
            layout => Stated(of(layout)).Select(entry => new FieldPlace<string?>($"{entry.Where}.{field}", read(entry.Mask), entry.Named, entry.Subjects)), mustState);

    private static FieldRow<SketchLayout> NamesAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, string rule, FieldTakes<string?> takes, Func<SketchLayout, PaintMaskJson, IEnumerable<string?>> read,
        Func<SketchLayout, IReadOnlyCollection<string>>? ids = null) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{path}.{field}", noun, rule, Severity.Refusal, takes,
            layout => Stated(of(layout)).SelectMany(entry => read(layout, entry.Mask).Select(name => new FieldPlace<string?>($"{entry.Where}.{field}", name, entry.Named, entry.Subjects))), Ids: ids);

    private static FieldRow<SketchLayout> NumberAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, NumberIn takes, Func<PaintMaskJson, double?> read, string? reason = null)
    {
        var inner = field.Length == 0 ? "" : $".{field}";
        return new FieldRow<SketchLayout, double?>(Layout, $"{path}{inner}", noun, RequestRules.Unreadable, Severity.Refusal, takes,
            layout => Stated(of(layout)).Select(entry => new FieldPlace<double?>($"{entry.Where}{inner}", read(entry.Mask), $"a mask of {entry.Named}", entry.Subjects)), Reason: reason);
    }

    private static IEnumerable<FieldPlace<TValue>> Outlines<TValue>(PlacedPaint paint, string field, Func<PaintOutlineJson, TValue> read) =>
        Rules(paint.Layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 })
            .Select(entry => new FieldPlace<TValue>($"paint[{entry.At}].outline{field}", read(entry.Rule.Outline!), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));

    private static IEnumerable<string> Outlined(PlacedPaint paint) => (paint.Layout.Modifiers ?? []).Select(modifier => modifier.Id).Concat(paint.Places);

    private static bool IsWord(PaintMaskJson mask) => mask.Of is { } word && ThingWords.Listed(word);

    private static IEnumerable<string> Sought(SketchLayout layout) =>
        SketchLayout.Stack(layout).Where(layer => !layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.Modifiers ?? []).Select(modifier => modifier.Id)).Concat(PropIds(layout, fluids: true)).Concat(Houses(layout));

    private static HashSet<string> Later(SketchLayout layout) =>
        [.. SketchLayout.Stack(layout).Where(layer => layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>()).Concat(PropIds(layout, fluids: false)).Except(Sought(layout))];

    /// <summary>The ids of the houses a layout builds from a style.</summary>
    internal static HashSet<string> Houses(SketchLayout layout) =>
        [.. LayoutFields.Props(layout).Where(prop => LayoutFields.Text(prop, "kind") == PieceKinds.House).Select(prop => LayoutFields.Text(prop, "id")).OfType<string>()];

    /// <summary>The house whose blocks <paramref name="rule"/> paints, or null for the ground.</summary>
    internal static string? PaintedHouse(PaintRuleJson rule, IReadOnlySet<string> houses) =>
        (rule.Masks ?? []).FirstOrDefault(mask => AtOf(mask, houses) && !mask!.Not)?.Of;

    /// <summary>The hall <paramref name="rule"/> paints and its parts, or null for no hall.</summary>
    internal static (string Id, IReadOnlyList<string> Parts)? PaintedHall(PaintRuleJson rule, IReadOnlySet<string> halls) =>
        (rule.Masks ?? []).FirstOrDefault(mask => AtOf(mask, halls) && !mask!.Not) is { Of: { } of } mask
            ? (of, mask.Parts is { Count: > 0 } parts ? parts : Enclosure.PaintedParts) : null;

    private static bool AtOf(PaintMaskJson? mask, IReadOnlySet<string> houses) =>
        mask is { Kind: MaskKinds.Blocks, Of: { } of, Side: null or MaskSides.At } && houses.Contains(of);

    /// <summary>What <paramref name="rule"/> paints, in words: the ground with houses left out, or a house or hall and its parts.</summary>
    internal static string PaintsOf(PaintRuleJson rule, IReadOnlySet<string> houses, IReadOnlySet<string> halls)
    {
        var named = (rule.Masks ?? []).OfType<PaintMaskJson>()
            .Where(mask => mask is { Kind: MaskKinds.Blocks, Side: null or MaskSides.At, Of: not null } && (houses.Contains(mask.Of) || halls.Contains(mask.Of))).ToList();
        if (named.FirstOrDefault(mask => !mask.Not) is not { } painted) return houses.Count > 0 ? "ground, houses left out" : "ground";
        if (named.Any(mask => !mask.Not && houses.Contains(mask.Of!) && mask.Of != painted.Of && houses.Contains(painted.Of!)))
            return "nothing: two houses";
        var kind = houses.Contains(painted.Of!) ? "house" : "hall";
        var parts = painted.Parts is { Count: > 0 } stated ? $": {string.Join(", ", stated)}" : "";
        var left = named.Where(mask => mask.Not && mask.Of == painted.Of && mask.Parts is { Count: > 0 }).SelectMany(mask => mask.Parts!).ToList();
        return $"{kind} {painted.Of}{parts}{(left.Count > 0 ? $", {string.Join(", ", left)} left out" : "")}";
    }

    internal static HashSet<string> Halls(SketchLayout layout) =>
        [.. SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes).Where(shape => shape.Operation == ShapeOperations.Enclose).Select(shape => shape.Id)];

    private static FieldRow<SketchLayout> NullMasksAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of) =>
        new FieldRow<SketchLayout, string?>(Layout, path, "mask", RequestRules.Unreadable, Severity.Refusal, new TextThat("an object with a `kind`", _ => false),
            layout => of(layout).Where(entry => entry.Mask is null)
                .Select(entry => new FieldPlace<string?>(entry.Where, "null", $"a mask of {entry.Named}", entry.Subjects)));

    private static IEnumerable<FieldRow<SketchLayout>> OfHouseRules()
    {
        IEnumerable<(PaintRuleJson Rule, int At, string House)> Painting(SketchLayout layout)
        {
            var houses = Houses(layout);
            return Rules(layout).Where(entry => !entry.Rule.Off).Select(entry => (entry.Rule, entry.At, House: PaintedHouse(entry.Rule, houses)!))
                .Where(entry => entry.House is not null);
        }

        yield return new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.kind", "kind", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("left out of a rule that paints a house: a house has no slope and no depth", _ => false),
            layout => Painting(layout).SelectMany(entry => (entry.Rule.Masks ?? []).Select((mask, at) => (mask, at))
                .Where(stated => stated.mask is { Kind: MaskKinds.Slope or MaskKinds.Depth })
                .Select(stated => new FieldPlace<string?>($"paint[{entry.At}].masks[{stated.at}].kind", stated.mask!.Kind, $"a mask of paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))));

        yield return new FieldRow<SketchLayout, string?>(Layout, "paint[].patchFloor", "number", RequestRules.Unread, Severity.Complaint,
            new TextThat("left out: a rule on a house is not held to a smallest patch", _ => false),
            layout => Painting(layout).Where(entry => entry.Rule.PatchFloor is > 0)
                .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].patchFloor", $"{entry.Rule.PatchFloor}", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));

        yield return new FieldRow<SketchLayout, string?>(Layout, "paint[].label", "label", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("left out: a path is laid before the houses, so move it above the first rule that names one", _ => false),
            layout =>
            {
                var houses = Houses(layout);
                var live = Rules(layout).Where(entry => !entry.Rule.Off).ToList();
                var first = live.FindIndex(entry => (entry.Rule.Masks ?? []).Any(mask => mask?.Of is { } of && houses.Contains(of)));
                return first < 0 ? [] : live.Skip(first).Where(entry => entry.Rule.Label == PaintLabels.Path).Select(entry =>
                    new FieldPlace<string?>($"paint[{entry.At}].label", PaintLabels.Path,
                        $"paint rule '{entry.Rule.Id}', after '{live[first].Rule.Id}'", [entry.Rule.Id]));
            });

        yield return new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.of", "id", SketchRules.DrawsNothing, Severity.Complaint,
            new TextThat("one house: a block belongs to one, so this rule paints nothing", _ => false),
            layout =>
            {
                var houses = Houses(layout);
                return Rules(layout).Where(entry => (entry.Rule.Masks ?? []).Where(mask => AtOf(mask, houses) && !mask!.Not).Select(mask => mask!.Of).Distinct().Count() > 1)
                    .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].masks", "two houses", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));
            });

        foreach (var (rule, takes, parts) in new (string Rule, BlockOf Takes, string[]? Parts)[]
        {
            (HouseStyleRules.OreMaterial, HouseStyleFields.NoOre, null),
            (HouseStyleRules.SurfacingWall, HouseStyleFields.NoSurfacing, [StampParts.Wall, StampParts.Gable, StampParts.PostAndBeam]),
            (HouseStyleRules.SnowAndIce, HouseStyleFields.NoFrozen, [StampParts.Wall, StampParts.Gable, StampParts.PostAndBeam, StampParts.Roof, StampParts.Porch]),
            (HouseStyleRules.GlowstoneLight, HouseStyleFields.NoBareLight, null),
        })
            yield return new FieldRow<SketchLayout, IReadOnlyList<(int Id, int Data)>?>(Layout, "paint[].material", "block", rule, Severity.Complaint, takes,
                layout => Painting(layout).Where(entry => parts is null || Reaches(entry.Rule, entry.House, parts))
                    .Select(entry => new FieldPlace<IReadOnlyList<(int Id, int Data)>?>($"paint[{entry.At}].material", LaidBy(entry.Rule), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));
    }

    private static bool Reaches(PaintRuleJson rule, string house, string[] parts)
    {
        var masks = (rule.Masks ?? []).OfType<PaintMaskJson>().Where(mask => mask.Of == house && mask.Side is null or MaskSides.At).ToList();
        var named = masks.FirstOrDefault(mask => !mask.Not)?.Parts ?? [.. StampParts.OfHouse];
        var left = masks.Where(mask => mask.Not).SelectMany(mask => mask.Parts ?? [.. StampParts.OfHouse]);
        return named.Except(left).Any(parts.Contains);
    }

    private static IReadOnlyList<(int Id, int Data)>? LaidBy(PaintRuleJson rule)
    {
        if (rule.Material is not { } json) return null;
        try { return [.. Materials.Laid(TerrainThemeJson.DeserializeMaterial(json.GetRawText()))]; }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private static IEnumerable<string> PropIds(SketchLayout layout, bool fluids) =>
        LayoutFields.Props(layout).Where(prop => LayoutFields.Text(prop, "kind") == PieceKinds.Fluid == fluids).Select(prop => LayoutFields.Text(prop, "id")).OfType<string>();
}
