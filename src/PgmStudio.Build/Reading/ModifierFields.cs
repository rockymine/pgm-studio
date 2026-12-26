using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The fields each terraform operation reads beside those every modifier has.</summary>
public static class ModifierFields
{
    private static readonly string[] Ground = ["soft", "mode"];

    private static readonly IReadOnlyDictionary<string, string[]> ByOperation = new Dictionary<string, string[]>
    {
        [ModifierOps.Mound] = [.. Ground, "rise", "power", "join"],
        [ModifierOps.Crater] = [.. Ground, "floor", "flat", "slope", "melt", "join"],
        [ModifierOps.Level] = [.. Ground, "top", "inner", "outer"],
        [ModifierOps.Noise] = [.. Ground, "sizes"],
        [ModifierOps.Ridge] = [.. Ground, "rise"],
        [ModifierOps.Butte] = [.. Ground, "top", "cliff", "talus", "apron"],
        [ModifierOps.Spire] = [.. Ground, "top", "taper"],
        [ModifierOps.Scarp] = [.. Ground, "height", "side", "cliff", "talus", "apron"],
        [ModifierOps.Canyon] = [.. Ground, "depth", "bed", "wall", "ledges"],
        [ModifierOps.River] = [.. Ground, "depth", "water", "bank"],
        [ModifierOps.Road] = [.. Ground, "grade", "shoulder"],
        [ModifierOps.Gullies] = [.. Ground, "count", "depth", "wander", "sharpness"],
        [ModifierOps.Warp] = [.. Ground, "amount", "cell"],
        [ModifierOps.Profile] = [.. Ground, "floor", "side", "steps", "talus", "apron"],
        [ModifierOps.Coast] = [.. Ground, "level", "shelf", "depth", "slope"],
        [ModifierOps.Lumps] = [.. Ground, "count", "across", "heights", "stretch", "angle", "rough", "power"],
        [ModifierOps.Shatter] = [.. Ground, "cell", "amount", "tilt", "gap", "depth", "wander"],
        [ModifierOps.Tunnel] = ["cover", "mouth", "sag", "wander", "undulation", "max_climb", "level_mouths", "brush", "dress"],
        [ModifierOps.Chamber] = ["floor", "height", "cover", "dress"],
        [ModifierOps.Shaft] = ["floor", "ladder", "dress"],
    };

    /// <summary>Every field that only some operations read, by its name in the document.</summary>
    public static IReadOnlyDictionary<string, PropertyInfo> Own { get; } = typeof(SketchModifierJson).GetProperties()
        .Where(property => property.Name is not (nameof(SketchModifierJson.Id) or nameof(SketchModifierJson.Name) or nameof(SketchModifierJson.Op)
            or nameof(SketchModifierJson.Off) or nameof(SketchModifierJson.Mask) or nameof(SketchModifierJson.Masks)))
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    /// <summary>The names of the fields an operation reads, beside those every modifier has.</summary>
    public static IReadOnlyList<string> ReadBy(string op) => ModifierOps.Seeded.Contains(op) ? [.. ByOperation[op], "seed"] : ByOperation[op];

    /// <summary>Every field a modifier states that its operation does not read, one row for each operation.</summary>
    public static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        .. ModifierOps.All.Select(op => new FieldRow<SketchLayout, string?>("layout", "modifiers[]", "field", RequestRules.Unread,
            Severity.Complaint, new WordOf(ReadBy(op)), layout => Stated(layout, op))),
    ];

    /// <summary>The checked fields of the outlines a mask is made of.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Masks { get; } =
    [
        .. OutlineFields.Rows<SketchLayout>(
            new OutlineUse("layout", Areas, OutlineKinds.Masks, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint, [OutlineKinds.Polygon],
                Rough: [OutlineKinds.Rectangle, OutlineKinds.Polygon, OutlineKinds.Ellipse, OutlineKinds.Polyline], Loosens: false),
            layout => AreasOf(layout).Select(area => area.At)),
        new FieldRow<SketchLayout, string?>("layout", $"{Areas}.rough", "`rough` on a", SketchRules.NamesNothing, Severity.Refusal, new WordOf(ModifierOps.Rough),
            layout => AreasOf(layout).Where(area => area.At.Outline.Rough is not null && ModifierOps.All.Contains(area.Op))
                .Select(area => new FieldPlace<string?>($"{area.At.Where}.rough", area.Op, area.At.Named, area.At.Subjects))),
        .. OutlineFields.Rough<SketchLayout>("layout", "modifiers[].rough", SketchRules.NamesNothing, layout => (layout.Modifiers ?? [])
            .Select((modifier, at) => (modifier, at)).Where(entry => entry.modifier is { Op: ModifierOps.Lumps, Rough: not null })
            .Select(entry => new FieldPlace<StatedRough>($"modifiers[{entry.at}].rough", entry.modifier.Rough!, $"modifier '{entry.modifier.Id}'", [entry.modifier.Id]))),
    ];

    private static IEnumerable<(string Op, OutlineAt At)> AreasOf(SketchLayout layout) =>
        (layout.Modifiers ?? []).SelectMany((modifier, at) => (modifier.Mask?.Areas ?? []).Select((area, index) =>
            (modifier.Op, new OutlineAt(area, $"modifiers[{at}].mask.areas[{index}]", $"the area of modifier '{modifier.Id}'", [modifier.Id]))))
            .Where(area => area.Item2.Outline is not null);

    private const string Areas = "modifiers[].mask.areas[]";

    private const string Listed = "modifiers[].masks[]";

    private static readonly string[] Cutting = [ModifierOps.River, ModifierOps.Coast, ModifierOps.Tunnel, ModifierOps.Chamber, ModifierOps.Shaft];

    /// <summary>The checked fields of the masks of a modifier, which names ground shapes and nothing else.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Listings { get; } =
    [
        new FieldRow<SketchLayout, string?>("layout", Listed, "mask", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("an object with a `kind` and an `of`", _ => false),
            layout => (layout.Modifiers ?? []).SelectMany((modifier, at) => (modifier.Masks ?? [])
                .Select((mask, index) => (mask, index)).Where(entry => entry.mask is null)
                .Select(entry => new FieldPlace<string?>($"modifiers[{at}].masks[{entry.index}]", "null",
                    $"a mask of modifier '{modifier.Id}'", [modifier.Id])))),
        Mask("kind", "kind", RequestRules.Unreadable, new WordOf([MaskKinds.Blocks]), mask => [mask.Mask.Kind], mustState: true),
        Mask("of", "id", SketchRules.NamesNothing, new StatedId(), mask => [mask.Mask.Of], layout => GroundShapes(layout).Select(shape => shape.Id), mustState: true),
        Mask("of", "id", SketchRules.NamesNothing, new StatedId("hall"), mask => mask.Mask.Parts is { Count: > 0 } ? [mask.Mask.Of] : [],
            layout => GroundShapes(layout).Where(shape => shape.Operation == ShapeOperations.Enclose).Select(shape => shape.Id)),
        Mask("parts", "part", RequestRules.Unreadable, new TextThat("`floor`: a roof is no target, a hill on it alone would end at its edge as a cliff", part => part == StampParts.Floor),
            mask => mask.Mask.Parts?.Select(part => part ?? "null") ?? []),
        Mask("parts", "part", RequestRules.Unreadable, new TextThat("left out: water and carves shape no floor", _ => false),
            mask => Cutting.Contains(mask.Modifier.Op) ? mask.Mask.Parts ?? [] : []),
        Mask("", "field", RequestRules.Unreadable, new TextThat("left out: a modifier's mask reads `of`, `parts` and `not`", _ => false),
            mask => Others(mask.Mask)),
    ];

    private static IEnumerable<string> Others(PaintMaskJson mask) => typeof(PaintMaskJson).GetProperties()
        .Where(property => property.Name is not (nameof(PaintMaskJson.Kind) or nameof(PaintMaskJson.Of) or nameof(PaintMaskJson.Parts) or nameof(PaintMaskJson.Not))
            && property.GetValue(mask) is not null)
        .Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    private static IEnumerable<SketchShape> GroundShapes(SketchLayout layout) =>
        SketchLayout.Stack(layout).Where(layer => !layer.OfPiece).SelectMany(layer => layer.Shapes).Where(shape => shape.Id.Length > 0);

    private static FieldRow<SketchLayout> Mask(string field, string noun, string rule, FieldTakes<string?> takes,
        Func<(SketchModifierJson Modifier, PaintMaskJson Mask), IEnumerable<string?>> read,
        Func<SketchLayout, IEnumerable<string>>? ids = null, bool mustState = false)
    {
        var path = field.Length == 0 ? "" : $".{field}";
        return new FieldRow<SketchLayout, string?>("layout", $"{Listed}{path}", noun, rule, Severity.Refusal, takes,
            layout => (layout.Modifiers ?? []).SelectMany((modifier, at) => (modifier.Masks ?? []).SelectMany((mask, index) =>
                mask is null ? [] : read((modifier, mask)).Select(value => new FieldPlace<string?>($"modifiers[{at}].masks[{index}]{path}", value,
                    $"a mask of modifier '{modifier.Id}'", [modifier.Id])))),
            mustState, Ids: ids is null ? null : layout => ids(layout).ToHashSet(StringComparer.Ordinal));
    }

    private static IEnumerable<FieldPlace<string?>> Stated(SketchLayout layout, string op) =>
        (layout.Modifiers ?? []).SelectMany((modifier, at) => modifier.Op != op ? [] : Own
            .Where(field => field.Value.GetValue(modifier) is not null)
            .Select(field => new FieldPlace<string?>($"modifiers[{at}].{field.Key}", field.Key, $"{op} '{modifier.Id}'", [modifier.Id])));
}
