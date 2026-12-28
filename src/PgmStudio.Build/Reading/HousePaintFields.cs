using PgmStudio.Build.Masks;
using System.Text.Json;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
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
        Refused("paint[].masks[].of", "id", "left out: a house's rule paints its own house", mask => mask.Of),
        Refused("paint[].masks[].side", "side", "left out: a house's rule reads its own blocks only", mask => mask.Side),
        RefusedRule("paint[].outline", "outline", "left out: a house's rule paints its own house", rule => rule.Outline is null ? null : "outline"),
        RefusedRule("paint[].label", "label", "left out: a house is no path", rule => rule.Label),
        RefusedRule("paint[].biome", "field", "left out: a house's rule paints blocks, not a biome", rule => rule.Biome is null ? null : "biome"),
        RefusedRule("paint[].patchFloor", "number", "left out: a rule on a house is not held to a smallest patch", rule => rule.PatchFloor?.ToString()),
        RefusedRule("paint[].material", "material", "a terrain material", rule => rule.Material is null ? "none" : null),
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(Document, "paint[].id", "id", SketchRules.ThingIdTwice, Severity.Refusal, new OwnId(),
            paint => paint.Select((rule, at) => new FieldPlace<string?>($"paint[{at}].id", rule.Id, "a paint rule")),
            MustState: true, Ids: paint => [.. paint.Select(rule => rule.Id)]),
    ];

    /// <summary>What keeps a stated paint from being read or laid, by its path.</summary>
    public static Findings Refused(JsonElement? stated, string field)
    {
        if (stated is not { } rules || rules.ValueKind == JsonValueKind.Null) return Findings.None;
        try { return new Findings(Check(rules.Deserialize<List<PaintRuleJson>>()).Refusals.Select(fault => fault with { Field = field + fault.Field?["paint".Length..] })); }
        catch (JsonException fault) { return Findings.Of(JsonFaults.Said(RequestRules.Unreadable, fault, field)); }
    }

    /// <summary>Every fault in the rules of a paint, by their paths.</summary>
    public static Findings Check(IReadOnlyList<PaintRuleJson>? paint)
    {
        if (paint is not { Count: > 0 }) return Findings.None;
        List<Finding> missing = [.. paint.Index().Where(rule => rule.Item is null)
            .Select(rule => new Finding(RequestRules.Unreadable, $"`paint[{rule.Index}]` is null, not a paint rule", Field: $"paint[{rule.Index}]"))];
        if (missing.Count > 0) return missing;
        var findings = new List<Finding>(FieldCheck.Of(Left, paint));
        for (var at = 0; at < paint.Count; at++)
            if (paint[at].Material is { } material)
                try { TerrainThemeJson.DeserializeMaterial(material.GetRawText()); }
                catch (Exception fault) when (fault is JsonException or NotSupportedException) { findings.Add(JsonFaults.Said(RequestRules.Unreadable, fault, $"paint[{at}].material")); }
        findings.AddRange(FieldCheck.Of(PaintRuleFields.Rows, OnAHouse(paint)));
        return findings;
    }

    /// <summary>Whether a rule reads nothing outside its own house.</summary>
    internal static bool OnItsHouse(PaintRuleJson rule) =>
        (rule.Masks ?? []).All(mask => mask is { Of: null, Side: null or MaskSides.At, Kind: not (MaskKinds.Slope or MaskKinds.Depth) });

    /// <summary>What a rule of a house paints, in words.</summary>
    public static string PaintsOf(PaintRuleJson rule)
    {
        var masks = (rule.Masks ?? []).OfType<MaskJson>().ToList();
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
        var layout = SketchLayout.Parse($$$"""{"dressing":{"props":[{"id":"{{{House}}}","kind":"{{{PieceKinds.House}}}"}]}}""")!;
        layout.Paint = [.. paint.Select(rule => Named(rule, House))];
        return layout;
    }

    /// <summary>A house's rule as the rule of a map that names <paramref name="house"/>.</summary>
    internal static PaintRuleJson Named(PaintRuleJson stated, string house)
    {
        var rule = JsonSerializer.Deserialize<PaintRuleJson>(JsonSerializer.Serialize(stated, Copying), Copying)!;
        (rule.Outline, rule.Label, rule.PatchFloor) = (null, null, null);
        foreach (var mask in (rule.Masks ?? []).OfType<MaskJson>())
            (mask.Of, mask.Side) = (mask is { Kind: MaskKinds.Blocks, Parts: not null } ? house : null, null);
        rule.Masks = [.. rule.Masks ?? [], new MaskJson { Kind = MaskKinds.Blocks, Of = house }];
        return rule;
    }

    private static FieldRow<IReadOnlyList<PaintRuleJson>> Refused(string field, string noun, string wanted, Func<MaskJson, string?> read) =>
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(Document, field, noun, RequestRules.Unreadable, Severity.Refusal, new TextThat(wanted, _ => false),
            paint => paint.SelectMany((rule, at) => (rule.Masks ?? []).Select((mask, index) => new FieldPlace<string?>(
                $"paint[{at}].masks[{index}].{field.Split('.')[^1]}", mask is null ? null : read(mask), $"a mask of paint rule '{rule.Id}'"))));

    private static FieldRow<IReadOnlyList<PaintRuleJson>> RefusedRule(string field, string noun, string wanted, Func<PaintRuleJson, string?> read) =>
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(Document, field, noun, RequestRules.Unreadable, Severity.Refusal, new TextThat(wanted, _ => false),
            paint => paint.Select((rule, at) =>
                new FieldPlace<string?>($"paint[{at}].{field.Split('.')[^1]}", read(rule), $"paint rule '{rule.Id}'")));
}
