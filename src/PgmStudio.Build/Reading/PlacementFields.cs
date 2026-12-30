using PgmStudio.Measures;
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
            layout => Read(layout).SelectMany(entry => Unworded(entry.Line)
                .Select(word => new FieldPlace<string?>($"{entry.Where}.for", word ?? "null", entry.Named, entry.Subjects))),
            Ids: layout => Named(layout)),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("a piece that is placed: one drawn in layers is asked at its foot, so its line takes no `parts`", _ => false),
            layout => Read(layout).Where(entry => entry.Line.Masks is { Count: > 0 } && entry.Line.Parts is not null).SelectMany(entry => (entry.Line.For ?? []).Where(DrawnIds(layout).Contains)
                .Select(word => new FieldPlace<string?>($"{entry.Where}.for", word, entry.Named, entry.Subjects)))),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.masks", "list", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("at least one mask, or the id of a studio row to exempt from it", _ => false),
            layout => Read(layout).Where(entry => entry.Line.Masks is not { Count: > 0 } && entry.Line.Measure is null && !PlacementRules.Named.Contains(entry.Line.Id) && Ruled(entry.Line) is null && PlacementRules.OwnOf(entry.Line) is null)
                .Select(entry => new FieldPlace<string?>($"{entry.Where}.masks", "none", entry.Named, entry.Subjects)), MustState: true),
        .. PaintRuleFields.MaskRows($"{Lines}.masks[]", Masks, standing: true),
        Said("measure", "word", "masks: this rule is stated with them and takes no number or reading",
            line => PlacementRules.SaidByMasks(line.Id) && StatesNumberOrReading(line) ? ["stated"] : []),
        Own("measure", "word", "a reading a studio rule prints for the same `for`, as `GET /api/rules` states it"),
        Own("value", "word", "`value`, where the reading takes several"),
        OwnWords("to", line => Way(line) ? null : line.To, printed => printed.From is null ? printed.To : null),
        WayWords("from", line => line.From, ids: false),
        WayWords("to", line => line.To, ids: false),
        WayWords("via", line => line.Via, ids: true),
        Said("from", "word", "left out: only a rule of the ways reads where a way starts, goes or is high",
            line => PlacementRules.OwnOf(line) is not null && !Way(line) && (line.From ?? line.Via) is { } said ? said : []),
        Said("high", "number", "2 to 8, on a rule of the ways", line => line.High is { } high && (high is < 2 or > 8 || (PlacementRules.OwnOf(line) is not null && !Way(line))) ? [Text(high)] : []),
        OwnWords("only", line => line.Only, printed => [.. printed.Only ?? [], .. printed.Without ?? []]),
        OwnWords("without", line => line.Without, printed => [.. printed.Only ?? [], .. printed.Without ?? []]),
        Said("only", "word", "left out: `for` says which pieces",
            line => PlacementRules.OwnOf(line) is not null && line.For is not [PlacementRules.MapWord] ? line.Only ?? [] : []),
        Said("without", "word", "left out: a rule of a region has no pieces to leave out",
            line => PlacementRules.OwnOf(line) is { Model: { } model } && PlacementRules.RuledBy(model) is { Subject.Kind: SubjectKind.Region } ? line.Without ?? [] : []),
        Own("id", "id", "a studio rule's own id, or an own rule with a reading a studio rule prints"),
        Said("least", "number", "`least` or `most` stated", line => PlacementRules.OwnOf(line) is { Least: null, Most: null } ? ["none"] : []),
        Said("verdict", "word", "`complaint`, `report` or left out: only a line with masks declines",
            line => PlacementRules.OwnOf(line) is not null && line.Verdict is { } said && said is not (PlacementRules.Complaint or Vocabulary.Verdicts.Report) ? [said] : []),
        Said("only", "word", "left out: only a rule of the map counts kinds", line => PlacementRules.OwnOf(line) is not null && line.Only is not null && line.For is not [PlacementRules.MapWord] ? ["only"] : []),
        Said("masks", "word", "left out: a line under this id states a number, a verdict or nothing",
            line => line.Masks is { Count: > 0 } && PlacementRules.RuledBy(line.Id) is not null && !PlacementRules.Named.Contains(line.Id) ? ["masks"] : []),
        Said("id", "id", "a rule a line may change: this one refuses the map", line => Ruled(line) is { Verdict: Severity.Refusal } rule && Changes(line, rule) ? [line.Id] : []),
        .. ReadingRows(),
        Said("share", "share", "left out: a share is read on a line with masks", line => (Ruled(line) is not null || PlacementRules.OwnOf(line) is not null) && line.Share is { } share ? [Text(share)] : []),
        Said("least", "number", "left out: this rule has no number",
            line => Ruled(line) is { } rule && PlacementRules.MeasureLineOf(rule) is null && (line.Least ?? line.Most) is { } number ? [Text(number)] : []),
        Said("least", "number", "at most `most`", line => LeastAndMost(line) is var (least, most) && least > most ? [Text(least!.Value)] : []),
        Said("verdict", "word", "`complaint` or `report`, or left out: only a line with masks declines",
            line => Ruled(line) is { Verdict: not Severity.Refusal } rule && line.Verdict is { } said && !Verdicts(rule).Contains(said) ? [said] : []),
        Said("least", "number", "`least`, `most` or `verdict` stated, or the reading left out to lift the rule",
            line => Ruled(line) is not null && PlacementRules.StatesAReading(line) && (line.Least ?? line.Most) is null && line.Verdict is null ? ["none"] : []),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.for", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("the word the rule's own line prints: it is asked of nothing narrower", _ => false),
            layout => Read(layout).SelectMany(entry => Ruled(entry.Line) is { Subject.Kind: not SubjectKind.Piece } rule && entry.Line.For is { Count: > 0 } words
                    && !words.ToHashSet().SetEquals(PlacementRules.ForOf(rule))
                ? words.Select(word => new FieldPlace<string?>($"{entry.Where}.for", word ?? "null", entry.Named, entry.Subjects)) : [])),
        Said("parts", "part", "at least one part, or left out to ask the ground under the foot", line => line.Parts is { Count: 0 } ? ["none"] : []),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.parts", "part", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat($"`{PieceKinds.Whole}`, a part the studio builds, or a part a recipe of the map names", _ => false),
            layout => Read(layout).Where(entry => Ruled(entry.Line) is null && PlacementRules.OwnOf(entry.Line) is null).SelectMany(entry => (entry.Line.Parts ?? []).Where(part => part is null || !Parts(layout).Contains(part))
                .Select(part => new FieldPlace<string?>($"{entry.Where}.parts", part ?? "null", entry.Named, entry.Subjects)))),
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.parts", "part", SketchRules.DrawsNothing, Severity.Complaint,
            new TextThat("a part that a piece of `for` has: this line asks nothing of it", _ => false),
            layout => Read(layout).Where(entry => Ruled(entry.Line) is null && PlacementRules.OwnOf(entry.Line) is null).SelectMany(entry => Missing(layout, entry.Line)
                .Select(part => new FieldPlace<string?>($"{entry.Where}.parts", part, entry.Named, entry.Subjects)))),
        Said("parts", "part", "left out: a plant or a water column has no parts",
            line => line.Parts is not null && (line.For ?? []).Any(word => word is PieceKinds.Flora or PieceKinds.Fluid) ? ["parts"] : []),
        Said("share", "share", "a share from 0 to 1", line => line.Share is < 0 or > 1 ? [Text(line.Share.Value)] : []),
        Said("share", "share", "1 where a line has two masks: each asks all of the blocks", line => line is { Share: < 1, Masks.Count: > 1 } ? [Text(line.Share!.Value)] : []),
        Said("share", "share", "left out: it is read on a line with `parts`", line => line is { Share: not null, Parts: null } ? [Text(line.Share.Value)] : []),
        Said("verdict", "word", $"`{PlacementRules.Decline}` or `{PlacementRules.Complaint}`",
            line => Ruled(line) is null && PlacementRules.OwnOf(line) is null && line.Verdict is { } said && said != PlacementRules.Decline && said != PlacementRules.Complaint ? [said] : []),
        Said("verdict", "word", "left out, or the masks stated too: a line without masks lets the piece stand",
            line => Ruled(line) is null && PlacementRules.OwnOf(line) is null && line is { Verdict: PlacementRules.Decline or PlacementRules.Complaint, Masks: null or { Count: 0 } } ? [line.Verdict] : []),
        Said("masks", "word", $"`{PieceKinds.OtherPieces}` with `not`, at the place itself, on a line with `parts` whose masks all ask that nothing takes a block",
            line => (line.Masks ?? []).Any(mask => mask?.Of == PieceKinds.OtherPieces) && (line.Parts is null || !line.Masks!.All(PlacementRules.IsLoss)) ? [PieceKinds.OtherPieces] : []),
    ];

    private static FieldRow<SketchLayout> OwnWords(string field, Func<PlacementRuleJson, IReadOnlyList<string>?> read, Func<PlacementRuleJson, IReadOnlyList<string>?> printed)
    {
        var known = CriteriaCatalogue.All.Select(PlacementRules.MeasureLineOf).OfType<PlacementRuleJson>().SelectMany(line => printed(line) ?? []).ToHashSet(StringComparer.Ordinal);
        bool Known(string word, HashSet<string> named) => known.Contains(word) || PieceKinds.Listed(word) || Words.Contains(word) || named.Contains(word);
        bool Worded(string word, HashSet<string> named, int words) => known.Contains(word)
            || (words == 1 && PlacementRules.Sided(word) is { } sided ? Known(sided.Named, named) : Known(word, named));
        return new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.{field}", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat("a kind, a use, a recipe name, the id of a piece, or a word a studio rule prints there", _ => false),
            layout => Named(layout) is var named ? Read(layout).Where(entry => PlacementRules.OwnOf(entry.Line) is not null)
                .SelectMany(entry => (read(entry.Line) ?? []).Where(word => word is null || !Worded(word, named, read(entry.Line)!.Count))
                    .Select(word => new FieldPlace<string?>($"{entry.Where}.{field}", word ?? "null", entry.Named, entry.Subjects))) : []);
    }

    private static bool Way(PlacementRuleJson line) => PlacementRules.OwnOf(line) is { Ways: not null };

    private static string WayList => string.Join(", ", Seated.Words.Select(word => $"`{word}`"));

    private static FieldRow<SketchLayout> WayWords(string field, Func<PlacementRuleJson, IReadOnlyList<string>?> read, bool ids) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{Lines}.{field}", "word", SketchRules.NamesNothing, Severity.Refusal,
            new TextThat($"`own` or `enemy` if wanted, then one of {WayList}{(ids ? ", or the id of a piece" : "")}", _ => false),
            layout => Named(layout) is var named ? Read(layout).Where(entry => Way(entry.Line))
                .SelectMany(entry => (read(entry.Line) ?? []).Where(word => word is null || !(Seated.Words.Contains(WayQuestion.Named(word).Word) || (ids && named.Contains(word))))
                    .Select(word => new FieldPlace<string?>($"{entry.Where}.{field}", word ?? "null", entry.Named, entry.Subjects))) : []);

    private static Criterion? Ruled(PlacementRuleJson line) =>
        line.Masks is { Count: > 0 } || (PlacementRules.AsksNothing(line) && PlacementRules.Named.Contains(line.Id)) ? null : PlacementRules.RuledBy(line.Id);

    private static IEnumerable<string?> Unworded(PlacementRuleJson line)
    {
        var rule = Ruled(line);
        if (rule is { Subject.Kind: not SubjectKind.Piece }) return [];
        IReadOnlyList<string> own = rule is not null ? PlacementRules.ForOf(rule)
            : PlacementRules.OwnOf(line) is not { Model: { } model } ? PlacementRules.PrintedFor(line)
            : PlacementRules.ForOf(CriteriaCatalogue.All.First(criterion => criterion.Name == model));
        return (line.For ?? []).Where(word => word is null || (!Words.Contains(word) && !own.Contains(word)));
    }

    private static (double? Least, double? Most) LeastAndMost(PlacementRuleJson line) =>
        PlacementRules.OwnOf(line) is { } own ? (own.Least, own.Most)
        : Ruled(line) is { } rule && PlacementRules.MeasureLineOf(rule) is { } printed ? (line.Least ?? printed.Least, line.Most ?? printed.Most) : (null, null);

    private static bool Unread(PlacementRuleJson line) =>
        !PlacementRules.SaidByMasks(line.Id) && PlacementRules.RuledBy(line.Id) is null && PlacementRules.OwnOf(line) is null && StatesNumberOrReading(line);

    private static FieldRow<SketchLayout> Own(string field, string noun, string expected) =>
        Said(field, noun, expected, line => Unread(line) && PlacementRules.Unreadable(line) is var (at, value) && at == field ? [value] : []);

    private static bool StatesNumberOrReading(PlacementRuleJson line) =>
        line.Masks is not { Count: > 0 } && ((line.Least ?? line.Most) is not null || PlacementRules.StatesAReading(line));

    private static bool Changes(PlacementRuleJson line, Criterion rule) =>
        PlacementRules.AsksNothing(line) || (line.Verdict is { } said && said != Vocabulary.Verdicts.Of(rule.Verdict))
        || (PlacementRules.MeasureLineOf(rule) is var printed && ((line.Least is { } least && least != printed?.Least) || (line.Most is { } most && most != printed?.Most)));

    private static string[] Verdicts(Criterion rule)
    {
        var own = Vocabulary.Verdicts.Of(rule.Verdict);
        if (PlacementRules.MeasureLineOf(rule) is not null) return [own, Vocabulary.Verdicts.Complaint, Vocabulary.Verdicts.Report];
        return rule.Verdict is Severity.Complaint or Severity.Decline ? [own, Vocabulary.Verdicts.Complaint, Vocabulary.Verdicts.Report] : [own];
    }

    private static IEnumerable<FieldRow<SketchLayout>> ReadingRows() =>
    [
        Same("measure", line => line.Measure), Same("way", line => line.Way), Same("value", line => line.Value), Same("at", line => line.At),
        Same("to", line => line.To), Same("over", line => line.Over), Same("only", line => line.Only), Same("without", line => line.Without),
        Same("parts", line => line.Parts), Same("from", line => line.From), Same("via", line => line.Via), Same("high", line => line.High),
    ];

    private static FieldRow<SketchLayout> Same(string field, Func<PlacementRuleJson, object?> read) =>
        Said(field, "word", "what the rule's own line prints, or left out: another reading is an own rule, under its own id",
            line => Ruled(line) is { } rule && read(line) is { } stated
                && (PlacementRules.MeasureLineOf(rule) is not { } printed || Written(stated) != Written(read(printed))) ? [Written(stated)] : []);

    private static string Written(object? value) => JsonSerializer.Serialize(value, DressingJson.Options);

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
