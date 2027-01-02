using PgmStudio.Build.Masks;
using System.Text.Json;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of the paint of a house.</summary>
public static class HousePaintFields
{
    private const string Document = "house paint";
    private const string House = "own house";

    private static readonly JsonSerializerOptions Copying = new(JsonSerializerDefaults.Web);

    private static readonly IReadOnlyList<FieldRow<IReadOnlyList<PaintRuleJson>>> Left =
    [
        PaintListFields.Refused(Document, "paint[].masks[].of", "id", "left out: a house's rule paints its own house", mask => mask.Of),
        PaintListFields.Refused(Document, "paint[].masks[].side", "side", "left out: a house's rule reads its own blocks only", mask => mask.Side),
        PaintListFields.RefusedRule(Document, "paint[].outline", "outline", "left out: a house's rule paints its own house", rule => rule.Outline is null ? null : "outline"),
        PaintListFields.RefusedRule(Document, "paint[].recipe", "field", "left out: a block list is laid by a rule of the map", rule => rule.Recipe is null ? null : "recipe"),
        PaintListFields.RefusedRule(Document, "paint[].countsFrom", "field", "left out: a house counts from its own faces", rule => rule.CountsFrom),
        PaintListFields.RefusedRule(Document, "paint[].label", "label", "left out: a house is no path", rule => rule.Label),
        PaintListFields.RefusedRule(Document, "paint[].biome", "field", "left out: a house's rule paints blocks, not a biome", rule => rule.Biome is null ? null : "biome"),
        PaintListFields.RefusedRule(Document, "paint[].patchFloor", "number", "left out: a rule on a house is not held to a smallest patch", rule => rule.PatchFloor?.ToString()),
        .. PaintListFields.Rows(Document),
    ];

    /// <summary>What keeps a stated paint from being read or laid, by its path.</summary>
    public static Findings Refused(JsonElement? stated, string field)
    {
        if (stated is not { } rules || rules.ValueKind == JsonValueKind.Null) return Findings.None;
        try { return new Findings(Check(rules.Deserialize<List<PaintRuleJson>>()).Refusals.Select(fault => fault with { Field = field + fault.Field?["paint".Length..] })); }
        catch (JsonException fault) { return Findings.Of(JsonFaults.Said(RequestRules.Unreadable, fault, field)); }
    }

    /// <summary>Every fault in the rules of a paint, by their paths.</summary>
    public static Findings Check(IReadOnlyList<PaintRuleJson>? paint) => PaintListFields.Check(paint, Left, OnAHouse);

    /// <summary>Whether a rule reads nothing outside its own house.</summary>
    internal static bool OnItsHouse(PaintRuleJson rule) =>
        (rule.Masks ?? []).All(mask => mask is { Of: null, Side: null or MaskSides.At, Kind: not (MaskKinds.Slope or MaskKinds.Depth) });

    /// <summary>What a rule of a house paints, in words.</summary>
    public static string PaintsOf(PaintRuleJson rule)
    {
        var masks = (rule.Masks ?? []).ToList();
        var parts = masks.Where(mask => !mask.Not).SelectMany(mask => mask.Parts ?? []).ToList();
        var left = masks.Where(mask => mask.Not).SelectMany(mask => mask.Parts ?? []).ToList();
        var said = parts.Count > 0 ? $"house: {string.Join(", ", parts)}" : "house";
        if (left.Count > 0) said += $", {string.Join(", ", left)} left out";
        foreach (var height in masks.Where(mask => mask.Kind == MaskKinds.Height && (mask.From ?? mask.To) is not null))
            said += $", courses {height.From?.ToString() ?? "any"} to {height.To?.ToString() ?? "any"} over the floor";
        return said;
    }

    private static SketchLayout OnAHouse(IReadOnlyList<PaintRuleJson> paint)
    {
        var layout = SketchLayout.Parse($$$"""{"dressing":{"pieces":[{"id":"{{{House}}}","kind":"{{{PieceKinds.House}}}"}]}}""")!;
        layout.Paint = [.. paint.Select(rule => Named(rule, House))];
        return layout;
    }

    /// <summary>A house's rule as the rule of a map that names <paramref name="house"/>.</summary>
    internal static PaintRuleJson Named(PaintRuleJson stated, string house)
    {
        var rule = JsonSerializer.Deserialize<PaintRuleJson>(JsonSerializer.Serialize(stated, Copying), Copying)!;
        (rule.Outline, rule.Label, rule.PatchFloor, rule.CountsFrom) = (null, null, null, null);
        foreach (var mask in (rule.Masks ?? []))
            (mask.Of, mask.Side) = (mask is { Kind: MaskKinds.Blocks, Parts: not null } ? house : null, null);
        rule.Masks = [.. rule.Masks ?? [], new MaskJson { Kind = MaskKinds.Blocks, Of = house }];
        return rule;
    }
}
