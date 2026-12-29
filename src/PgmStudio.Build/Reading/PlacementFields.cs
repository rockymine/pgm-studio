using PgmStudio.Build.Place;
using System.Globalization;
using System.Text.Json;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The fields of a map's placement lines.</summary>
internal static class PlacementFields
{
    private const string Layout = "layout";
    private const string Lines = "dressing.placement[]";

    private static readonly string[] Words = [PieceKinds.House, PieceKinds.Chest, PieceKinds.Boulder, PieceKinds.Tree, PieceKinds.Object, PieceKinds.Cloud, PieceKinds.Flora, PieceKinds.Fluid, StatedRecipes.Bridge];

    internal static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.id", "id", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("an id", _ => true),
            layout => Read(layout).Select(entry => new FieldPlace<string?>($"{entry.Where}.id", entry.Line.Id, entry.Named, entry.Subjects)), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("at least one of a kind, a use, a recipe name or the id of a piece", word => word.Length > 0),
            layout => Read(layout).Where(entry => entry.Line.For is not { Count: > 0 })
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.for", "", entry.Named, entry.Subjects)), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal, new StatedId(),
            layout => Read(layout).SelectMany(entry => (entry.Line.For ?? []).Where(word => word is null || !Words.Contains(word))
                .Select(word => new FieldPlace<string?>($"{entry.Where}.for", word ?? "null", entry.Named, entry.Subjects))),
            Ids: layout => Named(layout)),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("a piece that is placed: one drawn in layers is asked at its foot, so its line takes no `parts`", _ => false),
            layout => Read(layout).Where(entry => entry.Line.Masks is { Count: > 0 } && entry.Line.Parts is not null).SelectMany(entry => (entry.Line.For ?? []).Where(DrawnIds(layout).Contains)
                .Select(word => new FieldPlace<string?>($"{entry.Where}.for", word, entry.Named, entry.Subjects)))),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.masks", "list", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("at least one mask, or the id of a studio row to exempt from it", _ => false),
            layout => Read(layout).Where(entry => entry.Line.Masks is not { Count: > 0 } && !PlacementRules.Named.Contains(entry.Line.Id))
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.masks", "none", entry.Named, entry.Subjects)), MustState: true),
        .. PaintRuleFields.MaskRows($"{Lines}.masks[]", Masks, standing: true),
        Said("measure", "word", "left out: a rule with a number is printed in this form and no map changes it yet",
            line => line.Measure is null && line.Way is null && line.Value is null && line.At is null && line.To is null && line.Over is null
                && line.Only is null && line.Without is null && line.Least is null && line.Most is null ? [] : ["stated"]),
        Said("parts", "part", "at least one part, or left out to ask the ground under the foot", line => line.Parts is { Count: 0 } ? ["none"] : []),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.parts", "part", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat($"`{PieceKinds.Whole}`, a part the studio builds, or a part a recipe of the map names", _ => false),
            layout => Read(layout).SelectMany(entry => (entry.Line.Parts ?? []).Where(part => part is null || !Parts(layout).Contains(part))
                .Select(part => new FieldPlace<string?>($"{entry.Where}.parts", part ?? "null", entry.Named, entry.Subjects)))),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.parts", "part", SketchRules.DrawsNothing, Severity.Complaint,
            new TextThat("a part that a piece of `for` has: this line asks nothing of it", _ => false),
            layout => Read(layout).SelectMany(entry => Missing(layout, entry.Line)
                .Select(part => new FieldPlace<string?>($"{entry.Where}.parts", part, entry.Named, entry.Subjects)))),
        Said("parts", "part", "left out: a plant or a water column has no parts",
            line => line.Parts is not null && (line.For ?? []).Any(word => word is PieceKinds.Flora or PieceKinds.Fluid) ? ["parts"] : []),
        Said("share", "share", "a share from 0 to 1", line => line.Share is < 0 or > 1 ? [Text(line.Share.Value)] : []),
        Said("share", "share", "1 where a line has two masks: each asks all of the blocks", line => line is { Share: < 1, Masks.Count: > 1 } ? [Text(line.Share!.Value)] : []),
        Said("share", "share", "left out: it is read on a line with `parts`", line => line is { Share: not null, Parts: null } ? [Text(line.Share.Value)] : []),
        Said("verdict", "word", $"`{PlacementRules.Decline}` or `{PlacementRules.Complaint}`",
            line => line.Verdict is { } said && said != PlacementRules.Decline && said != PlacementRules.Complaint ? [said] : []),
        Said("verdict", "word", "left out, or the masks stated too: a line without masks lets the piece stand",
            line => line is { Verdict: PlacementRules.Decline or PlacementRules.Complaint, Masks: null or { Count: 0 } } ? [line.Verdict] : []),
        Said("masks", "word", $"`{PieceKinds.OtherPieces}` with `not`, at the place itself, on a line with `parts` whose masks all ask that nothing takes a block",
            line => (line.Masks ?? []).Any(mask => mask?.Of == PieceKinds.OtherPieces) && (line.Parts is null || !line.Masks!.All(PlacementRules.IsLoss)) ? [PieceKinds.OtherPieces] : []),
    ];

    private static readonly string[] Built = [PieceKinds.Whole, StampParts.Foot, StampParts.Trunk, StampParts.Crown, StampParts.Rock, StampParts.Lobe, StampParts.Chest, StampParts.Lid, StampParts.Body, StampParts.Bed, .. StampParts.OfHouse];

    private static FieldRow<SketchLayout> Said(string field, string noun, string expected, Func<PlacementRuleJson, IEnumerable<string>> wrong) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.{field}", noun, RequestRules.Unreadable, Severity.Refusal, new TextThat(expected, _ => false),
            layout => Read(layout).SelectMany(entry => wrong(entry.Line).Select(value => new FieldPlace<string?>($"{entry.Where}.{field}", value, entry.Named, entry.Subjects))));

    private static string Text(double number) => number.ToString(CultureInfo.InvariantCulture);

    private static HashSet<string> Parts(SketchLayout layout) =>
    [
        .. Built,
        .. layout.Dressing is { ValueKind: JsonValueKind.Object } dressing && dressing.TryGetProperty("recipes", out var recipes) && recipes.ValueKind == JsonValueKind.Object
            ? recipes.EnumerateObject().Where(recipe => recipe.Value.ValueKind == JsonValueKind.Object && recipe.Value.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                .SelectMany(recipe => recipe.Value.GetProperty("parts").EnumerateArray())
                .Select(part => part.ValueKind == JsonValueKind.Object && part.TryGetProperty("name", out var name) ? name.GetString() : null).OfType<string>()
            : [],
    ];

    private static IEnumerable<string> Missing(SketchLayout layout, PlacementRuleJson line)
    {
        if (line is not { Parts: { } parts, For: { } words }) return [];
        var known = Parts(layout);
        var reached = words.Select(word => Reached(layout, word)).ToList();
        if (reached.Any(has => has is null) || reached.Sum(has => has!.Count) == 0) return [];
        var had = reached.SelectMany(has => has!).SelectMany(piece => piece).ToHashSet(StringComparer.Ordinal);
        var loss = line.Masks is { Count: > 0 } masks && masks.All(PlacementRules.IsLoss);
        return parts.Where(part => part is not null && part != PieceKinds.Whole && (loss || part != StampParts.Foot)
            && known.Contains(part) && !had.Contains(part));
    }

    private static List<IReadOnlyList<string>>? Reached(SketchLayout layout, string word)
    {
        var pieces = PaintRuleFields.Pieces(layout);
        IReadOnlyList<string> Of(System.Text.Json.JsonElement placement) => LayoutFields.Text(placement, "kind") == PieceKinds.Chest
            ? Chests : LayoutFields.Text(placement, "id") is { } id && pieces.TryGetValue(id, out var piece) ? piece.Parts : [];
        var placed = LayoutFields.Pieces(layout).Where(placement => word == LayoutFields.Text(placement, "id")
            || word == LayoutFields.Text(placement, "kind") || word == LayoutFields.Text(placement, "recipe")).ToList();
        if (word == PieceKinds.Chest) return [Chests];
        if (pieces.TryGetValue(word, out var kind) && PieceKinds.Listed(word)) return [kind.Parts, .. placed.Select(Of)];
        return placed.Count > 0 ? [.. placed.Select(Of)] : null;
    }

    private static readonly string[] Chests = [StampParts.Foot, StampParts.Chest, StampParts.Lid];

    private static HashSet<string> Named(SketchLayout layout) =>
        [.. LayoutFields.RecipeNames(layout), .. LayoutFields.Pieces(layout).Where(piece => LayoutFields.Text(piece, "kind") is not PieceKinds.Path)
            .Select(piece => LayoutFields.Text(piece, "id")).OfType<string>(), .. DrawnIds(layout)];

    private static HashSet<string> DrawnIds(SketchLayout layout) => [.. (layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>()];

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
