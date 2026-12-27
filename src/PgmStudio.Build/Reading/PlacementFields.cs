using System.Text.Json;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The fields of a map's placement lines.</summary>
internal static class PlacementFields
{
    private const string Layout = "layout";
    private const string Lines = "dressing.placement[]";

    private static readonly string[] Words = [PieceKinds.House, PieceKinds.Chest, PieceKinds.Boulder, PieceKinds.Tree, PieceKinds.Object, PieceKinds.Cloud, StatedRecipes.Bridge];

    internal static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.id", "id", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("an id of its own: the studio's lines for goals, spawns, rooms, doors and kept ground are not replaced", id => !PlacementRules.Fixed.Contains(id)),
            layout => Read(layout).Select(entry => new FieldPlace<string?>($"{entry.Where}.id", entry.Line.Id, entry.Named, entry.Subjects)), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("at least one of a standing kind, a use, a recipe name or the id of a prop", word => word.Length > 0),
            layout => Read(layout).Where(entry => entry.Line.For is not { Count: > 0 })
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.for", "", entry.Named, entry.Subjects)), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal, new StatedId(),
            layout => Read(layout).SelectMany(entry => (entry.Line.For ?? []).Where(word => word is null || !Words.Contains(word))
                .Select(word => new FieldPlace<string?>($"{entry.Where}.for", word ?? "null", entry.Named, entry.Subjects))),
            Ids: layout => Named(layout)),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.masks", "list", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("at least one mask, or the id of a studio row to exempt from it", _ => false),
            layout => Read(layout).Where(entry => entry.Line.Masks is not { Count: > 0 } && PropCriteria.All.All(row => row.Name != entry.Line.Id))
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.masks", "none", entry.Named, entry.Subjects)), MustState: true),
        .. PaintRuleFields.MaskRows($"{Lines}.masks[]", Masks, standing: true),
    ];

    private static HashSet<string> Named(SketchLayout layout) =>
        [.. LayoutFields.StyleNames(layout), .. LayoutFields.Props(layout).Where(prop => LayoutFields.Text(prop, "kind") is not (PieceKinds.Flora or PieceKinds.Fluid or PieceKinds.Path))
            .Select(prop => LayoutFields.Text(prop, "id")).OfType<string>()];

    private static IEnumerable<StatedMask> Masks(SketchLayout layout) =>
        Read(layout).SelectMany(entry => (entry.Line.Masks ?? []).Select((mask, at) => new StatedMask(mask, $"{entry.Where}.masks[{at}]", entry.Named, entry.Subjects)));

    private static IEnumerable<(PlacementRuleJson Line, string Where, string Named, IReadOnlyList<string> Subjects)> Read(SketchLayout layout)
    {
        if (layout.Dressing is not { ValueKind: JsonValueKind.Object } dressing || !dressing.TryGetProperty("placement", out var lines) || lines.ValueKind != JsonValueKind.Array)
            yield break;
        var at = 0;
        foreach (var element in lines.EnumerateArray())
        {
            var where = $"dressing.placement[{at++}]";
            PlacementRuleJson? line;
            try { line = element.Deserialize<PlacementRuleJson>(DressingJson.Options); }
            catch (JsonException) { continue; }
            if (line is not null) yield return (line, where, $"placement line '{line.Id}'", line.Id.Length > 0 ? [line.Id] : []);
        }
    }
}
