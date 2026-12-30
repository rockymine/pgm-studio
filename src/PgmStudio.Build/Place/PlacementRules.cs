using PgmStudio.Build.Reading;
using PgmStudio.Build.Masks;
using System.Text.Json.Serialization;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The reading a measure line is divided by.</summary>
public sealed class MeasureReadingJson
{
    /// <summary>What is measured.</summary>
    [JsonPropertyName("measure"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureName? Measure { get; set; }

    /// <summary>How it is measured.</summary>
    [JsonPropertyName("way"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureWay? Way { get; set; }

    /// <summary>How many readings become one number; absent where one row takes the measure, way and place.</summary>
    [JsonPropertyName("value"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureValue? Value { get; set; }

    /// <summary>The place the measure finds by itself, a <see cref="MeasuredPlaces"/> word.</summary>
    [WordSet(typeof(MeasuredPlaces))]
    [JsonPropertyName("at"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? At { get; set; }

    /// <summary>The pieces or places measured to, each a word, its part after it and whose before it.</summary>
    [JsonPropertyName("to"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? To { get; set; }
}

/// <summary>A line about where a piece may stand, holding where every mask does, or what a rule with a number holds a measure to.</summary>
public sealed class PlacementRuleJson
{
    /// <summary>What the line is called; a later line of the same id counts for what it is for.</summary>
    [JsonPropertyName("id"), JsonPropertyOrder(0)] public string Id { get; set; } = "";

    /// <summary>The kinds, uses, ids or recipe names it is asked of.</summary>
    [JsonPropertyName("for"), JsonPropertyOrder(1)] public List<string> For { get; set; } = [];

    /// <summary>What is measured.</summary>
    [JsonPropertyName("measure"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureName? Measure { get; set; }

    /// <summary>How it is measured.</summary>
    [JsonPropertyName("way"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureWay? Way { get; set; }

    /// <summary>How many readings become one number; absent where one row takes the measure, way and place.</summary>
    [JsonPropertyName("value"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureValue? Value { get; set; }

    /// <summary>The place the measure finds by itself, a <see cref="MeasuredPlaces"/> word.</summary>
    [WordSet(typeof(MeasuredPlaces))]
    [JsonPropertyName("at"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? At { get; set; }

    /// <summary>The pieces or places measured to, each a word, its part after it and whose before it.</summary>
    [JsonPropertyName("to"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? To { get; set; }

    /// <summary>What a way starts at: words such as `spawn` or `own wool`; only a rule of the ways reads it.</summary>
    [JsonPropertyName("from"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? From { get; set; }

    /// <summary>What a way passes, in order: words or ids of pieces.</summary>
    [JsonPropertyName("via"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Via { get; set; }

    /// <summary>The open blocks over a way.</summary>
    [JsonPropertyName("high"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? High { get; set; }

    /// <summary>The reading the measure is divided by, or absent.</summary>
    [JsonPropertyName("over"), JsonPropertyOrder(3), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MeasureReadingJson? Over { get; set; }

    /// <summary>The only piece kinds a line on the whole map counts.</summary>
    [JsonPropertyName("only"), JsonPropertyOrder(3), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Only { get; set; }

    /// <summary>The piece kinds and house uses a line on the whole map leaves out.</summary>
    [JsonPropertyName("without"), JsonPropertyOrder(3), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Without { get; set; }

    /// <summary>The least the reading may be.</summary>
    [JsonPropertyName("least"), JsonPropertyOrder(6), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Least { get; set; }

    /// <summary>The most the reading may be.</summary>
    [JsonPropertyName("most"), JsonPropertyOrder(6), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Most { get; set; }

    /// <summary>What has to hold, asked at the top block of ground under the foot; none exempts.</summary>
    [JsonPropertyName("masks"), JsonPropertyOrder(4), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<MaskJson>? Masks { get; set; }

    /// <summary>The parts of the piece asked, at the place of each of their blocks; absent, the ground under the foot.</summary>
    [JsonPropertyName("parts"), JsonPropertyOrder(1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Parts { get; set; }

    /// <summary>The least share of the asked blocks at which every mask holds; absent, 1.</summary>
    [JsonPropertyName("share"), JsonPropertyOrder(5), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Share { get; set; }

    /// <summary>Decline or complaint, absent for decline; a measure line prints report and refusal too.</summary>
    [WordSet(typeof(PlacementVerdicts))]
    [JsonPropertyName("verdict"), JsonPropertyOrder(7), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Verdict { get; set; }
}

/// <summary>The lines that count for one thing.</summary>
/// <param name="Rows">The distance criteria asked, in order.</param>
/// <param name="Masked">The lines asked by their masks, the map's first.</param>
public sealed record CountingLines(IReadOnlyList<Criterion> Rows, IReadOnlyList<PlacementRuleJson> Masked)
{
    /// <summary>The studio rows a line of the map takes the place of, by name.</summary>
    public IReadOnlyList<string> Replaced { get; init; } = [];

    /// <summary>The distance rows the map's lines make.</summary>
    public IReadOnlyList<Criterion> Own { get; init; } = [];

    /// <summary>What the map's lines let a part lose.</summary>
    public IReadOnlyList<StatedLoss> Losses { get; init; } = [];

    /// <summary>The map's lines that count.</summary>
    public IReadOnlyList<PlacementRuleJson> Lines { get; init; } = [];

    /// <summary>The rows asked of a house's wall columns.</summary>
    public IReadOnlyList<Criterion> Walls => [.. Rows.Where(row => !OfEaves(row) && (PlacedCriteria.OfHouseWalls.Contains(row) || Own.Contains(row)))];

    /// <summary>The rows asked of walls and eaves.</summary>
    public IReadOnlyList<Criterion> Eaves => [.. Rows.Where(OfEaves)];

    /// <summary>The masked lines of a thing laid on a stated course: none of the ground under it.</summary>
    public IReadOnlyList<PlacementRuleJson> Aloft => [.. Masked.Where(line => line.Id != PlacementRules.SteepGround.Id)];

    /// <summary>Whether any line keeps the thing, of <paramref name="kind"/>, off a fluid.</summary>
    public bool KeepsOffFluid(string kind) => Masked.Any(line => line.Id == PlacedCriteria.PieceOffFluid.Name)
        || Rows.Any(row => row.Name == PlacedCriteria.PieceOffFluid.Name && row.Subject.Only!.Contains(kind));

    private static bool OfEaves(Criterion row) => PlacedCriteria.OfHouseEaves.Any(eaves => eaves.Name == row.Name);
}

/// <summary>The studio's own lines, written from the distance rows of <see cref="PlacedCriteria"/> and read back into them.</summary>
public static class PlacementRules
{
    private static readonly Criterion[] Rows = [.. PlacedCriteria.All.Where(row => row.Against is not null && row.Limits.Count > 0 && row.Reads?.Measure == MeasureName.Distance)];

    /// <summary>The studio's line that keeps a boulder off steep ground, asked column by column.</summary>
    public static PlacementRuleJson SteepGround { get; } = new()
    {
        Id = SlopeCriteria.BoulderOffSteepGround.Name, For = [PieceKinds.Boulder],
        Masks = [new MaskJson { Kind = MaskKinds.Slope, To = SlopeCriteria.BoulderMost }],
    };

    /// <summary>Whether <paramref name="row"/> is one the lines say.</summary>
    public static bool Holds(Criterion row) => Array.IndexOf(Rows, row) >= 0;

    /// <summary>The line that says what <paramref name="row"/> says of the kinds it is asked of.</summary>
    public static PlacementRuleJson LineOf(Criterion row) => LineFor(row, [.. row.Subject.Only!.Where(kind => row.ByKind?.ContainsKey(kind) != true)], row.Against!);

    private static PlacementRuleJson LineFor(Criterion row, List<string> kinds, Other against)
    {
        var within = row.Limits[0].Low!.Value - 1;
        return new PlacementRuleJson { Id = row.Name, For = kinds, Masks = [.. against.Subjects.Select(subject => Across(subject.Word!, within))] };
    }

    /// <summary>The lines of <paramref name="row"/>: what it says, then the exemptions of the uses it leaves out.</summary>
    public static IReadOnlyList<PlacementRuleJson> LinesOf(Criterion row) =>
    [
        LineOf(row),
        .. (row.ByKind ?? new Dictionary<string, Other>()).Select(own => LineFor(row, [own.Key], own.Value)),
        .. row.Subject.Without is { } without ? [new PlacementRuleJson { Id = row.Name, For = [.. without] }] : Array.Empty<PlacementRuleJson>(),
    ];

    /// <summary>The studio's lines for what grows and flows, asked column by column.</summary>
    public static IReadOnlyList<PlacementRuleJson> Cover { get; } =
    [
        Kept(PlacedCriteria.PieceOffDoorApproach, [PieceKinds.Fluid], PlayRegions.DoorApproach),
        Kept(PlacedCriteria.PieceOffKeptClear, [PieceKinds.Flora, PieceKinds.Fluid], PlayRegions.KeptClear),
        Kept(PlacedCriteria.PieceKeepsClear, [PieceKinds.Flora, PieceKinds.Fluid], BuildStages.GamePieces, PieceKinds.Spawner),
    ];

    private static PlacementRuleJson Kept(Criterion named, List<string> kinds, params string[] of) =>
        new() { Id = named.Name, For = kinds, Masks = [.. of.Select(word => Across(word, 0))] };

    private static MaskJson Across(string of, double within) => new() { Kind = MaskKinds.Blocks, Of = of, Side = MaskSides.Across, Within = within, Not = true };

    /// <summary>Every studio line, in the order asked.</summary>
    public static IReadOnlyList<PlacementRuleJson> All { get; } = [.. Rows.SelectMany(LinesOf), SteepGround, .. Cover];

    /// <summary>The lines a plant or water column is asked, the map's laid over the studio's.</summary>
    /// <param name="kind">Flora or fluid.</param>
    /// <param name="id">The id of the area or water.</param>
    /// <param name="map">The map's lines.</param>
    public static IReadOnlyList<PlacementRuleJson> ForCover(string kind, string id, IReadOnlyList<PlacementRuleJson>? map)
    {
        var lines = Cover.Where(line => line.For.Contains(kind)).ToDictionary(line => line.Id, StringComparer.Ordinal);
        foreach (var line in map ?? [])
            if (line.For.Any(word => word == kind || (!PieceKinds.Listed(word) && word == id))) lines[line.Id] = line;
        return [.. lines.Values.Where(line => line.Masks is { Count: > 0 })];
    }

    /// <summary>The distances of <paramref name="lines"/> as rows on one kind, and what else they ask.</summary>
    public static (IReadOnlyList<Criterion> Rows, IReadOnlyList<PlacementRuleJson> Masked) Split(IEnumerable<PlacementRuleJson> lines, string kind)
    {
        var (made, masked) = (new List<Criterion>(), new List<PlacementRuleJson>());
        foreach (var line in lines)
        {
            if (line.Parts is not null)
            {
                if (line.Masks is { Count: > 0 } && LossesOf(line, kind).Count == 0) masked.Add(line);
                continue;
            }
            var distances = (line.Masks ?? []).Where(IsDistance).ToList();
            made.AddRange(distances.GroupBy(mask => (int)mask.Within!.Value).Select(within => RowOf(line.Id, kind, [.. within], within.Key, line.Verdict != Complaint)));
            var rest = (line.Masks ?? []).Except(distances).ToList();
            if (rest.Count > 0) masked.Add(new PlacementRuleJson { Id = line.Id, For = line.For, Masks = rest, Verdict = line.Verdict });
        }
        return (made, masked);
    }

    /// <summary>The lines that count for one thing, the map's laid over the studio's.</summary>
    /// <param name="kind">The thing's kind.</param>
    /// <param name="use">What it is used as, or null.</param>
    /// <param name="id">Its id, or null.</param>
    /// <param name="recipe">The name of its recipe, or null.</param>
    /// <param name="map">The map's lines, a later one of an id over an earlier.</param>
    public static CountingLines For(string kind, string? use, string? id, string? recipe, IReadOnlyList<PlacementRuleJson>? map)
    {
        var own = new Dictionary<string, PlacementRuleJson>(StringComparer.Ordinal);
        foreach (var line in map ?? [])
            if (line.For.Any(word => word == kind || word == use || (!PieceKinds.Listed(word) && (word == id || word == recipe)))
                && (line.Masks is { Count: > 0 } || AsksNothing(line))) own[line.Id] = line;
        var (made, masked) = Split(own.Values, kind);
        if (SteepGround.For.Contains(kind) && !own.ContainsKey(SteepGround.Id)) masked = [.. masked, SteepGround];
        return new CountingLines([.. PlacedCriteria.All.Where(row => !own.ContainsKey(row.Name)), .. made], masked)
        {
            Replaced = [.. Named.Where(own.ContainsKey)], Own = [.. made], Losses = [.. own.Values.SelectMany(line => LossesOf(line, kind))], Lines = [.. own.Values],
        };
    }

    /// <summary>The name of every studio row a line without masks exempts from.</summary>
    public static IReadOnlyList<string> Named { get; } = [.. PlacedCriteria.All.Concat(LossCriteria.OfPieces).Append(LossCriteria.ObjectStandsWhole).Append(PieceCriteria.PieceHeld).Append(PieceCriteria.PieceMeetsByFace).Select(row => row.Name)];

    /// <summary>The losses a line on parts states, or none where it asks other masks.</summary>
    public static IReadOnlyList<StatedLoss> LossesOf(PlacementRuleJson line, string kind) =>
        line is { Parts: { } parts, Masks: { Count: > 0 } masks } && masks.All(IsLoss)
            ? [.. masks.SelectMany(mask => parts.Select(part => new StatedLoss(new PgmStudio.World.PieceId(kind, "", 0), line.Id,
                part == PieceKinds.Whole ? null : StampParts.Of(kind, part), mask.Of == PieceKinds.Ground, Math.Round(1 - (line.Share ?? 1), 4), line.Verdict != Complaint)))]
            : [];

    /// <summary>Whether <paramref name="mask"/> asks that no block of a part is taken by other pieces or ground.</summary>
    public static bool IsLoss(MaskJson mask) =>
        mask is { Kind: MaskKinds.Blocks, Of: PieceKinds.OtherPieces or PieceKinds.Ground, Side: null or MaskSides.At, Not: true, Within: null, Parts: null, Blocks: null or { Count: 0 }, Groups: null or { Count: 0 } };

    /// <summary>The verdict word of a line that only complains.</summary>
    public const string Complaint = "complaint";

    /// <summary>The verdict word of a line that refuses.</summary>
    public const string Decline = "decline";

    /// <summary>The line that says what a rule on a thing's lost blocks says.</summary>
    public static PlacementRuleJson LossLineOf(Criterion row)
    {
        var toGround = row.Subject.Part is not null;
        var limit = row.Limits[0];
        string[] of = toGround ? [PieceKinds.Ground]
            : row.Reads!.Found == MeasuredPlaces.LostByAPiece ? [PieceKinds.OtherPieces] : [PieceKinds.OtherPieces, PieceKinds.Ground];
        return new PlacementRuleJson
        {
            Id = row.Name,
            For = [.. row.Subject.Only ?? [row.Subject.Word!]],
            Parts = [row.Subject.Part ?? row.Against?.Word ?? PieceKinds.Whole],
            Masks = [.. of.Select(word => new MaskJson { Kind = MaskKinds.Blocks, Of = word, Not = true })],
            Share = limit.Unit == MeasureUnit.Share ? Math.Round(1 - limit.High!.Value, 4) : null,
            Verdict = row.Verdict == Severity.Complaint ? Complaint : null,
        };
    }

    /// <summary>The line a rule with a number says, or null for a relation or a rule without one.</summary>
    public static PlacementRuleJson? MeasureLineOf(Criterion row)
    {
        if (row.Reads is null || row.Limits.Count != 1) return null;
        var subject = row.Subject;
        var limit = row.Limits[0];
        var read = ReadingOf(row.Reads, row.Against);
        var line = new PlacementRuleJson { Id = row.Name, Measure = read.Measure, Way = read.Way, Value = read.Value, At = read.At, To = read.To };
        line.For = [.. ForOf(row)];
        line.Parts = subject.Part is { } part ? [part] : null;
        line.Only = subject.Kind == SubjectKind.Map && subject.Only is { } counted ? [.. counted] : null;
        line.Without = subject.Without is { } left ? [.. left] : null;
        line.Over = row.Over is { } over ? ReadingOf(over.Reads, over.Against) : null;
        if (row.Ways is { } ways)
        {
            line.From = [.. ways.From];
            line.To = [.. ways.To];
            line.Via = ways.Via is { } passed ? [.. passed] : null;
            line.High = ways.High;
        }
        line.Least = limit.Low;
        line.Most = limit.High;
        line.Verdict = Verdicts.Of(row.Verdict);
        return line;
    }

    /// <summary>Whether a line under <paramref name="name"/> is stated with masks: a distance, a loss or the steep ground line.</summary>
    public static bool SaidByMasks(string name) => name == SteepGround.Id || Rows.Any(row => row.Name == name) || LossCriteria.OfPieces.Any(row => row.Name == name);

    /// <summary>The criterion a line under <paramref name="name"/> states numbers, a verdict or nothing of, or null.</summary>
    public static Criterion? RuledBy(string name) => SaidByMasks(name) ? null : CriteriaCatalogue.All.FirstOrDefault(rule => rule.Name == name);

    /// <summary>The words the line of <paramref name="rule"/> names in <c>for</c>.</summary>
    public static IReadOnlyList<string> ForOf(Criterion rule) =>
        rule.Subject.Kind == SubjectKind.Map ? [MapWord]
        : rule.Subject.Kind == SubjectKind.Piece && rule.Subject.Only is { } only ? only
        : [rule.Subject.Word ?? AnyPiece];

    /// <summary>The words a lift of a studio row prints in <c>for</c>, or none for another line.</summary>
    public static IReadOnlyList<string> PrintedFor(PlacementRuleJson line) =>
        AsksNothing(line) && Named.Contains(line.Id) && RuledBy(line.Id) is { } rule ? ForOf(rule) : [];

    /// <summary>Whether a line asks nothing: it names a rule and what it is for, and no number, reading or verdict.</summary>
    public static bool AsksNothing(PlacementRuleJson line) => line is { Masks: null or { Count: 0 }, Verdict: null, Least: null, Most: null } && !StatesAReading(line);

    /// <summary>Whether a line states a part of what a rule reads.</summary>
    public static bool StatesAReading(PlacementRuleJson line) =>
        line.Measure is not null || line.Way is not null || line.Value is not null || line.At is not null || line.To is not null || line.Over is not null
        || line.Only is not null || line.Without is not null || line.From is not null || line.Via is not null || line.High is not null;

    /// <summary>What the map's lines state of the rules that take no masks, in their order, or null.</summary>
    /// <param name="map">The map's lines.</param>
    public static IReadOnlyList<StatedRule>? RulesOf(IReadOnlyList<PlacementRuleJson>? map)
    {
        var stated = new List<StatedRule>();
        foreach (var line in map ?? [])
            if (OwnOf(line) is { } own) stated.Add(own);
            else if (RuledBy(line.Id) is { } rule && line.Masks is not { Count: > 0 } && !(AsksNothing(line) && Named.Contains(line.Id) && !line.For.Contains(MapWord)))
                stated.Add(new StatedRule(rule.Name, ForOf(rule).All(line.For.Contains) ? null : line.For, line.Least, line.Most, line.Verdict, AsksNothing(line)));
        return stated.Count == 0 ? null : stated;
    }

    /// <summary>The own rule a line states, or null where it states none.</summary>
    public static StatedRule? OwnOf(PlacementRuleJson line)
    {
        if (line.Masks is { Count: > 0 } || line.Measure is null || line.For.Count == 0 || SaidByMasks(line.Id) || Named.Contains(line.Id)
            || CriteriaCatalogue.All.Any(rule => rule.Name == line.Id)) return null;
        var onMap = line.For is [MapWord];
        var models = CriteriaCatalogue.All.Where(rule => rule.Subject.Kind == SubjectKind.Map == onMap)
            .Select(rule => (Rule: rule, Printed: MeasureLineOf(rule)))
            .Where(model => model.Printed is { } printed && ReadsAlike(line, printed) && Judges(model.Rule, line.For))
            .OrderByDescending(model => Written(line.To) == Written(model.Printed!.To)).ToList();
        if (models.Count == 0) return null;
        var (found, said) = models[0];
        var ways = found.Ways is not { } asked ? null
            : new WayQuestion(line.From ?? asked.From, line.To ?? asked.To, line.Via ?? asked.Via, line.High ?? asked.High, asked.Wide);
        var to = ways is not null || line.To is null || Written(line.To) == Written(said!.To) ? null : line.To;
        var narrowed = onMap || ForOf(found).All(line.For.Contains) ? null : line.For;
        return new StatedRule(line.Id, narrowed, line.Least, line.Most, line.Verdict ?? Vocabulary.Verdicts.Complaint)
        {
            Model = found.Name, Ways = ways, Only = line.Only, Without = line.Without,
            Against = to is null ? null : to is [var one] ? Meant(one) : Other.AnyOf(to.SelectMany(word => Other.Called(word).Subjects).ToList()),
        };
    }

    private static Other Meant(string word)
    {
        if (CriteriaCatalogue.All.Select(rule => rule.Against).FirstOrDefault(against => against?.ToString() == word) is { } printed) return printed;
        return Sided(word) is { } sided ? Other.Called(sided.Named) with { Whose = sided.Whose } : Other.Called(word);
    }

    /// <summary>Whose <paramref name="word"/> says it is and the rest of it, or null where it names no one.</summary>
    public static (Whose Whose, string Named)? Sided(string word) =>
        word.Split(' ', 2) is [var first, var rest] && Enum.GetValues<Whose>().Where(whose => whose.Spoken() == first).ToList() is [var found]
            ? (found, rest) : null;

    /// <summary>The field that keeps a line from being an own rule, and its value.</summary>
    public static (string Field, string Value) Unreadable(PlacementRuleJson line)
    {
        var values = CriteriaCatalogue.All.Select(MeasureLineOf).OfType<PlacementRuleJson>()
            .Where(printed => ReadsAlike(line, printed, anyValue: true) && printed.Value is not null)
            .Select(printed => Written(printed.Value).Trim('"')).Distinct().Order(StringComparer.Ordinal).ToList();
        if (line.Value is null && values.Count > 1) return ("value", $"none (it takes {string.Join(" or ", values)})");
        var near = CriteriaCatalogue.All.Select(rule => rule.Name).Where(name => Wording.Near(name, line.Id)).Order(StringComparer.Ordinal).FirstOrDefault();
        return near is null ? ("measure", $"{Written(line.Measure).Trim('"')} {Written(line.Way).Trim('"')} for {string.Join(", ", line.For)}") : ("id", $"{line.Id} (close to the studio rule '{near}')");
    }

    private static bool ReadsAlike(PlacementRuleJson line, PlacementRuleJson printed, bool anyValue = false) =>
        (line.Measure, line.Way, line.At) == (printed.Measure, printed.Way, printed.At) && (anyValue || line.Value == printed.Value)
        && Written(line.Over) == Written(printed.Over) && Written(line.Parts) == Written(printed.Parts) && line.To is { Count: > 0 } == printed.To is { Count: > 0 };

    private static bool Judges(Criterion rule, IReadOnlyList<string> words) => rule.Subject.Kind switch
    {
        SubjectKind.Map => true,
        SubjectKind.Region => words.ToHashSet().SetEquals(ForOf(rule)),
        _ => rule.Subject is { Word: null, Only: null } || words.All(word => ForOf(rule).Contains(word) || !PieceKinds.Listed(word)),
    };

    private static string Written(object? value) => System.Text.Json.JsonSerializer.Serialize(value, DressingJson.Options);

    /// <summary>The word of <c>for</c> that stands for the whole map.</summary>
    public const string MapWord = "map";

    /// <summary>The word of <c>for</c> that stands for every piece but the ground.</summary>
    public const string AnyPiece = "piece";

    private static MeasureReadingJson ReadingOf(MeasureAsked asked, Other? against) => new()
    {
        Measure = asked.Measure,
        Way = asked.Way,
        Value = MeasureCatalogue.All.Count(row => (row.Asked.Measure, row.Asked.Way, row.Asked.Found) == (asked.Measure, asked.Way, asked.Found)) > 1 ? asked.Value : null,
        At = asked.Found,
        To = against is null ? null
            : against.Several is { } several ? [.. several.Select(subject => subject.Part is { } part ? $"{subject.Word} {part}" : subject.Word!)]
            : [against.ToString()],
    };

    private static bool IsDistance(MaskJson mask) =>
        mask is { Kind: MaskKinds.Blocks, Of.Length: > 0, Side: MaskSides.Across, Not: true, Within: not null, Parts: null, Blocks: null or { Count: 0 }, Groups: null or { Count: 0 } }
        && mask.Within == Math.Floor(mask.Within.Value);

    private static Criterion RowOf(string name, string kind, IReadOnlyList<MaskJson> masks, int within, bool declines)
    {
        var against = masks.SelectMany(mask => Other.Called(mask.Of!).Subjects).ToList();
        return PlacedCriteria.OfLine(name, kind, against is [var one] && one.Called is null ? new Other(one.Word!) : Other.AnyOf(against), within + 1, declines);
    }

    /// <summary>The row the lines of one name make: the first asks, a later one exempts.</summary>
    /// <param name="lines">The lines of one studio name, in order.</param>
    public static Criterion CriterionOf(IReadOnlyList<PlacementRuleJson> lines)
    {
        var said = lines[0];
        var row = Rows.Single(each => each.Name == said.Id);
        static Other Against(PlacementRuleJson line) =>
            line.Masks!.Select(mask => mask.Of!).ToList() is [var one] ? new Other(one) : Other.AnyOf(line.Masks!.Select(mask => mask.Of!).ToList());
        var own = lines.Skip(1).Where(line => line.Masks is not null).ToList();
        var exempt = lines.Skip(1).Where(line => line.Masks is null).SelectMany(line => line.For).ToList();
        var limit = row.Limits[0];
        return row with
        {
            Subject = row.Subject with { Only = [.. said.For, .. own.SelectMany(line => line.For)], Without = exempt.Count > 0 ? exempt : null },
            Against = Against(said),
            ByKind = own.Count > 0 ? own.SelectMany(line => line.For.Select(kind => (kind, Against(line)))).ToDictionary() : null,
            Limits = [limit with { Low = said.Masks![0].Within!.Value + 1 }],
        };
    }
}

/// <summary>The verdict words of a placement line.</summary>
public static class PlacementVerdicts
{
    /// <summary>Every verdict.</summary>
    public static readonly string[] All = [Vocabulary.Verdicts.Decline, Vocabulary.Verdicts.Complaint, Vocabulary.Verdicts.Report, Vocabulary.Verdicts.Refusal];
}
