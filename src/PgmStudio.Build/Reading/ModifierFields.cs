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
        [ModifierOps.Ridge] = [.. Ground, "rise", "wander"],
        [ModifierOps.Butte] = [.. Ground, "top", "cliff", "talus", "apron", "jag"],
        [ModifierOps.Spire] = [.. Ground, "top", "taper", "jag"],
        [ModifierOps.Scarp] = [.. Ground, "height", "side", "cliff", "talus", "apron"],
        [ModifierOps.Canyon] = [.. Ground, "depth", "bed", "wall", "ledges"],
        [ModifierOps.River] = [.. Ground, "depth", "water", "bank", "bed_material"],
        [ModifierOps.Road] = [.. Ground, "grade", "shoulder"],
        [ModifierOps.Gullies] = [.. Ground, "count", "depth", "wander", "sharpness"],
        [ModifierOps.Warp] = [.. Ground, "amount", "cell"],
        [ModifierOps.Profile] = [.. Ground, "floor", "side", "steps", "jag", "talus", "apron"],
        [ModifierOps.Coast] = [.. Ground, "level", "shelf", "depth", "slope", "bed_material"],
        [ModifierOps.Lumps] = [.. Ground, "count", "across", "heights", "stretch", "angle", "jag", "power"],
        [ModifierOps.Shatter] = [.. Ground, "cell", "amount", "tilt", "gap", "depth", "wander"],
        [ModifierOps.Tunnel] = ["cover", "mouth", "sag", "wander", "weave", "weave_waves", "undulation", "max_climb", "level_mouths", "brush", "dress"],
        [ModifierOps.Chamber] = ["floor", "height", "cover", "jag", "dress"],
        [ModifierOps.Shaft] = ["floor", "ladder", "dress"],
    };

    /// <summary>Every field that only some operations read, by its name in the document.</summary>
    public static IReadOnlyDictionary<string, PropertyInfo> Own { get; } = typeof(SketchModifierJson).GetProperties()
        .Where(property => property.Name is not (nameof(SketchModifierJson.Id) or nameof(SketchModifierJson.Name) or nameof(SketchModifierJson.Op)
            or nameof(SketchModifierJson.Off) or nameof(SketchModifierJson.Mask) or nameof(SketchModifierJson.Seed)))
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    /// <summary>The names of the fields an operation reads, beside those every modifier has.</summary>
    public static IReadOnlyList<string> ReadBy(string op) => ByOperation[op];

    /// <summary>Every field a modifier states that its operation does not read, one row for each operation.</summary>
    public static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        .. ModifierOps.All.Select(op => new FieldRow<SketchLayout, string?>("layout", "modifiers[]", "field", RequestRules.Unread,
            Severity.Complaint, new WordOf(ReadBy(op)), layout => Stated(layout, op))),
    ];

    /// <summary>The checked fields of the outlines a mask is made of.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Masks { get; } = OutlineFields.Rows<SketchLayout>(
        new OutlineUse("layout", "modifiers[].mask.areas[]", OutlineKinds.Masks, SketchRules.NamesNothing, SketchRules.DrawsNothing,
            Severity.Complaint, [OutlineKinds.Polygon]),
        layout => (layout.Modifiers ?? []).SelectMany((modifier, at) => (modifier.Mask?.Areas ?? []).Select((area, index) =>
            new OutlineAt(area, $"modifiers[{at}].mask.areas[{index}]", $"the area of modifier '{modifier.Id}'", [modifier.Id])))
            .Where(at => at.Outline is not null));

    private static IEnumerable<FieldPlace<string?>> Stated(SketchLayout layout, string op) =>
        (layout.Modifiers ?? []).SelectMany((modifier, at) => modifier.Op != op ? [] : Own
            .Where(field => field.Value.GetValue(modifier) is not null)
            .Select(field => new FieldPlace<string?>($"modifiers[{at}].{field.Key}", field.Key, $"{op} '{modifier.Id}'", [modifier.Id])));
}
