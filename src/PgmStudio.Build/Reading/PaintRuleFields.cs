using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The paint of a layout with the ids of the map's places.</summary>
/// <param name="Layout">The layout that states the paint rules.</param>
/// <param name="Places">The ids the places document states.</param>
public sealed record PlacedPaint(SketchLayout Layout, IReadOnlyCollection<string> Places);

/// <summary>The checked fields of the paint rules of a layout.</summary>
public static class PaintRuleFields
{
    private const string Layout = "layout";
    private const string Masks = "paint[].masks[]";
    private const int FarthestAcross = 8, FarthestUpright = 16;

    private static readonly string[] Span = ["from", "to"];

    private static readonly IReadOnlyDictionary<string, string[]> ByKind = new Dictionary<string, string[]>
    {
        [MaskKinds.Depth] = Span,
        [MaskKinds.Height] = Span,
        [MaskKinds.Slope] = Span,
        [MaskKinds.Blocks] = ["blocks", "groups", "of", "side", "within", "not"],
        [MaskKinds.Cell] = [.. Span, "seed", "cellSize", "jitter", "warp", "rise"],
        [MaskKinds.Voronoi] = [.. Span, "seed", "cellSize", "rise"],
        [MaskKinds.Noise] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Turbulence] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Electric] = [.. Span, "seed", "scale", "octaves", "rise"],
    };

    private static readonly IReadOnlyDictionary<string, PropertyInfo> OfOutline = typeof(StatedOutline).GetProperties()
        .Where(property => property.Name != nameof(StatedOutline.Type) && property.GetCustomAttribute<JsonPropertyNameAttribute>() is not null)
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    private static readonly IReadOnlyDictionary<string, PropertyInfo> Own = typeof(PaintMaskJson).GetProperties()
        .Where(property => property.Name is not (nameof(PaintMaskJson.Kind) or nameof(PaintMaskJson.Parts)))
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    /// <summary>The fields a mask of a kind reads, beside the kind itself.</summary>
    public static IReadOnlyList<string> ReadBy(string kind) => ByKind[kind];

    /// <summary>The fields a layout answers for without its places.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        .. OutlineFields.Rows<SketchLayout>(
            new OutlineUse(Layout, "paint[].outline", OutlineKinds.Painted, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint, [OutlineKinds.Polygon]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of: null or "" })
                .Select(entry => new OutlineAt(entry.Rule.Outline!, $"paint[{entry.At}].outline", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))),
        new FieldRow<SketchLayout, string?>(Layout, "paint[].outline", "field", RequestRules.Unread, Severity.Complaint, new WordOf(["of"]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 }).SelectMany(entry => Drawn(entry.Rule.Outline!)
                .Select(field => new FieldPlace<string?>($"paint[{entry.At}].outline.{field}", field, $"the outline of paint rule '{entry.Rule.Id}'", [entry.Rule.Id])))),
        Said("label", RequestRules.Unreadable, Severity.Refusal, new WordOf(PaintLabels.All), rule => rule.Label),
        Said("outline.ends", RequestRules.Unreadable, Severity.Refusal, new WordOf([.. SketchImages.EndsNamed.Keys]), rule => rule.Outline?.Ends),
        Said("outline.ends", RequestRules.Unread, Severity.Complaint, new TextThat("the ends of a `polyline`", _ => false),
            rule => rule.Outline is { Type: not OutlineKinds.Polyline } outline ? outline.Ends : null),
        Said("keepClear", RequestRules.Unread, Severity.Complaint, new TextThat("the ground of an `outline`", _ => false),
            rule => rule is { KeepClear: true, Outline: null } ? "true" : null),
        Word("kind", "kind", MaskKinds.All, mask => mask.Kind, mustState: true),
        .. ByKind.GroupBy(kind => string.Join(' ', kind.Value), kind => kind.Key).Select(kinds => new FieldRow<SketchLayout, string?>(Layout, Masks, "field", RequestRules.Unread, Severity.Complaint,
            new WordOf(ByKind[kinds.First()]), layout => Of(layout).Where(entry => kinds.Contains(entry.Mask.Kind)).SelectMany(entry => Own.Where(field => field.Value.GetValue(entry.Mask) is not (null or false))
                .Select(field => new FieldPlace<string?>($"{entry.Where}.{field.Key}", field.Key, $"the {entry.Mask.Kind} mask of {entry.Named}", entry.Subjects))))),
        Word("side", "side", MaskSides.All, mask => mask.Side),
        Names("parts", "part", RequestRules.Unreadable, new TextThat("left out of a paint rule: only a modifier reads `parts`", _ => false),
            (_, mask) => mask.Parts ?? []),
        Names("blocks", "block", SketchRules.NamesNothing, new TextThat("a block name of GET /api/blocks", name => PaintRuleReader.BlocksNamed(name).Count > 0),
            (_, mask) => mask.Blocks ?? []),
        Names("groups", "block group", SketchRules.NamesNothing, new WordOf([.. BlockGroups.All.Select(group => group.Name)]), (_, mask) => mask.Groups ?? []),
        Names("of", "id", SketchRules.NamesNothing, new TextThat("a ground shape, a modifier or a fluid: houses, trees and things are no ground", _ => false),
            (layout, mask) => mask.Of is { } id && Later(layout).Contains(id) ? [id] : []),
        Names("of", "id", SketchRules.NamesNothing, new StatedId(),
            (layout, mask) => mask.Of is { } id && !Later(layout).Contains(id) ? [id] : [], layout => Sought(layout).ToHashSet(StringComparer.Ordinal)),
        Names("of", "id", SketchRules.NamesNothing, new OwnId(), (_, mask) => [mask.Of], layout => [.. Sought(layout)]),
        Number("", "names", new NumberIn("names", Least: 1),
            mask => mask.Kind == MaskKinds.Blocks ? (mask.Of is { Length: > 0 } ? 1 : 0) + (mask.Blocks?.Count ?? 0) + (mask.Groups?.Count ?? 0) : null,
            "a `blocks` mask names `blocks`, `groups` or an id in `of`"),
        Number("within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestAcross), mask => MaskSides.Across.Contains(mask.Side) ? mask.Within : null),
        Number("within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestUpright), mask => MaskSides.Upright.Contains(mask.Side) ? mask.Within : null),
        new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.within", "distance", RequestRules.Unread, Severity.Complaint, new TextThat("the farthest block on a `side`", _ => false),
            layout => Of(layout).Where(entry => entry.Mask is { Kind: MaskKinds.Blocks, Within: not null, Side: null or MaskSides.At })
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.within", $"{entry.Mask.Within}", $"a mask of {entry.Named}", entry.Subjects))),
        .. new (string Field, Func<PaintMaskJson, double?> Read)[] { ("from", mask => mask.From), ("to", mask => mask.To) }.SelectMany(bound => new[]
        {
            Number(bound.Field, "course", new NumberIn("", Least: 1), mask => mask.Kind == MaskKinds.Depth ? bound.Read(mask) : null, "a depth counts from the top block, which is 1"),
            Number(bound.Field, "value", new NumberIn("", Least: 0, Most: 1), mask => mask.Kind == MaskKinds.Cell || MaskKinds.Noises.Contains(mask.Kind) ? bound.Read(mask) : null),
        }),
        Number("to", "span", new NumberIn("", Least: 0), mask => mask.To - mask.From, "`to` is not less than `from`"),
        Number("cellSize", "cell size", new NumberIn("blocks", Least: 1), mask => MaskKinds.Cells.Contains(mask.Kind) ? mask.CellSize ?? 0 : null),
        Number("scale", "scale", new NumberIn("blocks", Least: TerrainThemeRules.BrushFloor), mask => MaskKinds.Noises.Contains(mask.Kind) ? mask.Scale ?? 0 : null),
        Number("octaves", "octaves", new NumberIn("octaves", Least: 1, Most: 8), mask => mask.Octaves),
        Number("jitter", "jitter", new NumberIn("", Least: 0, Most: 100), mask => mask.Jitter),
        Number("warp", "warp", new NumberIn("blocks", Least: 0), mask => mask.Warp),
        Number("rise", "rise", new NumberIn("blocks", Least: 0), mask => mask.Rise),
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

    private static IEnumerable<(SketchPaintRuleJson Rule, int At)> Rules(SketchLayout layout) =>
        (layout.Paint ?? []).Select((rule, at) => (rule, at)).Where(entry => entry.rule is not null);

    private static IEnumerable<(PaintMaskJson Mask, string Where, string Named, IReadOnlyList<string> Subjects)> Of(SketchLayout layout) =>
        Rules(layout).SelectMany(entry => (entry.Rule.Masks ?? []).Select((mask, at) =>
            (mask, $"paint[{entry.At}].masks[{at}]", $"paint rule '{entry.Rule.Id}'", (IReadOnlyList<string>)[entry.Rule.Id])).Where(stated => stated.mask is not null));

    private static FieldRow<SketchLayout> Said(string field, string rule, Severity verdict, FieldTakes<string?> takes, Func<SketchPaintRuleJson, string?> read) =>
        new FieldRow<SketchLayout, string?>(Layout, $"paint[].{field}", field.Split('.')[^1], rule, verdict, takes,
            layout => Rules(layout).Select(entry => new FieldPlace<string?>($"paint[{entry.At}].{field}", read(entry.Rule), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));

    private static FieldRow<SketchLayout> Word(string field, string noun, string[] words, Func<PaintMaskJson, string?> read, bool mustState = false) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.{field}", noun, RequestRules.Unreadable, Severity.Refusal, new WordOf(words),
            layout => Of(layout).Select(entry => new FieldPlace<string?>($"{entry.Where}.{field}", read(entry.Mask), entry.Named, entry.Subjects)), mustState);

    private static FieldRow<SketchLayout> Names(string field, string noun, string rule, FieldTakes<string?> takes, Func<SketchLayout, PaintMaskJson, IEnumerable<string?>> read,
        Func<SketchLayout, IReadOnlyCollection<string>>? ids = null) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.{field}", noun, rule, Severity.Refusal, takes,
            layout => Of(layout).SelectMany(entry => read(layout, entry.Mask).Select(name => new FieldPlace<string?>($"{entry.Where}.{field}", name, entry.Named, entry.Subjects))), Ids: ids);

    private static FieldRow<SketchLayout> Number(string field, string noun, NumberIn takes, Func<PaintMaskJson, double?> read, string? reason = null)
    {
        var path = field.Length == 0 ? "" : $".{field}";
        return new FieldRow<SketchLayout, double?>(Layout, $"{Masks}{path}", noun, RequestRules.Unreadable, Severity.Refusal, takes,
            layout => Of(layout).Select(entry => new FieldPlace<double?>($"{entry.Where}{path}", read(entry.Mask), $"a mask of {entry.Named}", entry.Subjects)), Reason: reason);
    }

    private static IEnumerable<FieldPlace<TValue>> Outlines<TValue>(PlacedPaint paint, string field, Func<PaintOutlineJson, TValue> read) =>
        Rules(paint.Layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 })
            .Select(entry => new FieldPlace<TValue>($"paint[{entry.At}].outline{field}", read(entry.Rule.Outline!), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));

    private static IEnumerable<string> Outlined(PlacedPaint paint) => (paint.Layout.Modifiers ?? []).Select(modifier => modifier.Id).Concat(paint.Places);

    private static IEnumerable<string> Sought(SketchLayout layout) =>
        SketchLayout.Stack(layout).Where(layer => !layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.Modifiers ?? []).Select(modifier => modifier.Id)).Concat(PropIds(layout, fluids: true));

    private static HashSet<string> Later(SketchLayout layout) =>
        [.. SketchLayout.Stack(layout).Where(layer => layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>()).Concat(PropIds(layout, fluids: false)).Except(Sought(layout))];

    private static IEnumerable<string> PropIds(SketchLayout layout, bool fluids) =>
        LayoutFields.Props(layout).Where(prop => LayoutFields.Text(prop, "kind") == PieceKinds.Fluid == fluids).Select(prop => LayoutFields.Text(prop, "id")).OfType<string>();
}
