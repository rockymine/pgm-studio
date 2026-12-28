using PgmStudio.Build.Masks;
using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checks shared by every list of paint rules that is kept apart from a map's own.</summary>
internal static class PaintListFields
{
    /// <summary>The rows every such list is held to.</summary>
    /// <param name="document">What the list is called.</param>
    public static IReadOnlyList<FieldRow<IReadOnlyList<PaintRuleJson>>> Rows(string document) =>
    [
        RefusedRule(document, "paint[].material", "material", "a terrain material", rule => rule.Material is null ? "none" : null),
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(document, "paint[].id", "id", SketchRules.ThingIdTwice, Severity.Refusal, new OwnId(),
            paint => paint.Select((rule, at) => new FieldPlace<string?>($"paint[{at}].id", rule.Id, "a paint rule")),
            MustState: true, Ids: paint => [.. paint.Select(rule => rule.Id)]),
    ];

    /// <summary>Every fault in a list, by the paths of its rules.</summary>
    /// <param name="paint">The list.</param>
    /// <param name="rows">The rows it is held to.</param>
    /// <param name="onAMap">The list as the paint of a map.</param>
    public static Findings Check(IReadOnlyList<PaintRuleJson>? paint, IReadOnlyList<FieldRow<IReadOnlyList<PaintRuleJson>>> rows,
        Func<IReadOnlyList<PaintRuleJson>, SketchLayout> onAMap)
    {
        if (paint is not { Count: > 0 }) return Findings.None;
        List<Finding> missing = [.. paint.Index().Where(rule => rule.Item is null)
            .Select(rule => new Finding(RequestRules.Unreadable, $"`paint[{rule.Index}]` is null, not a paint rule", Field: $"paint[{rule.Index}]"))];
        if (missing.Count > 0) return missing;
        var findings = new List<Finding>(FieldCheck.Of(rows, paint));
        for (var at = 0; at < paint.Count; at++)
            if (paint[at].Material is { } material)
                try { TerrainThemeJson.DeserializeMaterial(material.GetRawText()); }
                catch (Exception fault) when (fault is JsonException or NotSupportedException) { findings.Add(JsonFaults.Said(RequestRules.Unreadable, fault, $"paint[{at}].material")); }
        return new Findings(findings.Concat(FieldCheck.Of(PaintRuleFields.Rows, onAMap(paint)).Where(fault => findings.All(said => said.Field != fault.Field))));
    }

    /// <summary>A row that refuses a field of a mask, saying what to state in its place.</summary>
    public static FieldRow<IReadOnlyList<PaintRuleJson>> Refused(string document, string field, string noun, string wanted, Func<MaskJson, string?> read) =>
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(document, field, noun, RequestRules.Unreadable, Severity.Refusal, new TextThat(wanted, _ => false),
            paint => paint.SelectMany((rule, at) => (rule.Masks ?? []).Select((mask, index) => new FieldPlace<string?>(
                $"paint[{at}].masks[{index}].{field.Split('.')[^1]}", mask is null ? null : read(mask), $"a mask of paint rule '{rule.Id}'"))));

    /// <summary>A row that refuses a field of a rule, saying what to state in its place.</summary>
    public static FieldRow<IReadOnlyList<PaintRuleJson>> RefusedRule(string document, string field, string noun, string wanted, Func<PaintRuleJson, string?> read) =>
        new FieldRow<IReadOnlyList<PaintRuleJson>, string?>(document, field, noun, RequestRules.Unreadable, Severity.Refusal, new TextThat(wanted, _ => false),
            paint => paint.Select((rule, at) =>
                new FieldPlace<string?>($"paint[{at}].{field.Split('.')[^1]}", read(rule), $"paint rule '{rule.Id}'")));
}
