using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using System.Text.Json;
using System.Reflection;
using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api;

/// <summary>The one list of rules: a row for each rule a check raises, then one for each criterion.</summary>
public static class RuleList
{
    /// <summary>The assemblies that declare rule ids; naming a type of each loads it.</summary>
    public static readonly Assembly[] Declaring =
    [
        typeof(ObjectiveRules).Assembly, typeof(RoomFrameRules).Assembly, typeof(EditRules).Assembly,
        typeof(PgmStudio.Build.Place.Recipe).Assembly, typeof(MapExport).Assembly, typeof(RulesEndpoint).Assembly,
    ];

    /// <summary>Every id the studio declares, with what its constant states.</summary>
    public static readonly IReadOnlyDictionary<string, RuleDoc> ById =
        RuleCatalog.Read(Declaring).ToDictionary(rule => rule.Rule, StringComparer.Ordinal);

    private static readonly IReadOnlyList<RuleDto> Unleveled =
        [.. ById.Values.Where(rule => rule.Name is not null).Select(Row), .. CriteriaCatalogue.All.Select(Row)];

    /// <summary>Every rule as this studio answers it, with the level a setting states.</summary>
    public static IEnumerable<RuleDto> Rows => Unleveled.Select(row =>
        RulePolicy.LevelOf(row.Rule) is { } level ? row with { Level = level.Level, LevelSource = level.Source } : row);

    private static readonly IReadOnlyDictionary<string, Criterion> ByName = CriteriaCatalogue.All.ToDictionary(rule => rule.Name, StringComparer.Ordinal);

    /// <summary>Every word <c>?for=</c> takes: each piece kind, and each word a criterion judges.</summary>
    public static IReadOnlyList<string> KindWords { get; } =
        [.. PieceKinds.All.Concat(CriteriaCatalogue.All.SelectMany(Judged)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Whether <paramref name="row"/> judges pieces of <paramref name="kind"/>; a rule without a criterion judges none.</summary>
    public static bool Judges(RuleDto row, string kind)
    {
        if (!ByName.TryGetValue(row.Name, out var rule) || rule.Subject.Without?.Contains(kind) == true) return false;
        var judged = Judged(rule);
        return judged.Contains(kind)
            || (PieceKinds.HouseUses.Contains(kind) && judged.Contains(PieceKinds.House))
            || (judged.Contains(PlacementRules.AnyPiece) && PieceKinds.All.Contains(kind) && !PieceKinds.OfTheGround.Contains(kind));
    }

    private static IReadOnlyList<string> Judged(Criterion rule) => rule.Subject switch
    {
        { Kind: SubjectKind.Piece, Word: null, Only: null, Part: StampParts.House } => [PieceKinds.House],
        { Kind: SubjectKind.Map, Only: { } counted } => counted,
        { Kind: SubjectKind.Region, Word: { } region } when RegionPieces.ByWord.TryGetValue(region, out var kinds) => [region, .. kinds],
        _ => PlacementRules.ForOf(rule),
    };

    private static RuleDto Row(RuleDoc rule)
    {
        var refuses = rule.RefusesAt is { Count: > 0 };
        return Declared(rule, new RuleDto(rule.Name!, rule.Group ?? "", refuses ? Verdicts.Refusal : rule.Verdict ?? Verdicts.Complaint, Asks: rule.Asks,
            Stops: refuses ? rule.Stops : null, RefusesAt: refuses ? rule.RefusesAt : null, Question: rule.Question));
    }

    private static RuleDto Row(Criterion criterion)
    {
        var rule = criterion.Alias is { } id ? ById[id] : null;
        var refuses = criterion.Verdict == Severity.Refusal;
        var row = new RuleDto(criterion.Name, criterion.Group, Verdicts.Of(criterion.Verdict), Asks: criterion.Asks, Fix: criterion.Fix,
            Stops: !refuses ? null : rule is { Stops: not RuleStop.None } ? rule.Stops : RuleStop.Finish,
            RefusesAt: refuses ? RefusesAt(criterion) : null,
            Question: rule is { Name: null } ? rule.Question : null, Criterion: Measured(criterion),
            Statement: Stated(criterion));
        return rule is null ? row : Declared(rule, row);
    }

    private static RuleDto Declared(RuleDoc rule, RuleDto row) => row with
    {
        Rule = rule.Rule, Family = rule.Family, Owner = rule.Owner, Means = rule.Means, Fix = rule.Fix, Category = rule.Category,
        Concerns = rule.Concerns is { Count: > 0 } about ? about : null, KeptInMinimal = rule.KeptInMinimal,
    };

    private static List<JsonElement>? Stated(Criterion criterion) =>
        PlacementRules.Holds(criterion) ? Serialized(PlacementRules.LinesOf(criterion))
        : LossCriteria.OfPieces.Contains(criterion) ? Serialized([PlacementRules.LossLineOf(criterion)])
        : criterion == SlopeCriteria.BoulderOffSteepGround ? Serialized([PlacementRules.SteepGround])
        : PlacementRules.MeasureLineOf(criterion) is { } measured ? Serialized([measured]) : null;

    private static List<JsonElement> Serialized(IReadOnlyList<PlacementRuleJson> lines) => [.. lines.Select(line => JsonSerializer.SerializeToElement(line))];

    private static string[] RefusesAt(Criterion criterion) =>
        criterion.Verdict != Severity.Refusal ? []
        : criterion.Alias is { } id && ById[id].Stops == RuleStop.Read ? [RuleMoments.List] : [RuleMoments.Stage, RuleMoments.Map];

    private static CriterionDto Measured(Criterion criterion)
    {
        var read = CriteriaCatalogue.Measure(criterion);
        return new(criterion.Subject.Word ?? (criterion.Subject is { Kind: Measures.SubjectKind.Piece, Only: { } kinds } ? string.Join(", ", kinds) : null) ?? criterion.Subject.Kind.ToString().ToLowerInvariant(), criterion.Subject.Part, criterion.Against?.Word, criterion.Against?.Whose,
            criterion.Relation, read?.Measure, read?.Way, read?.Value, read?.Found,
            [.. criterion.Limits.Select(held => new LimitDto(held.Name, held.Low, held.High, held.Unit, held.Counts, held.Spoken))], criterion.Over?.ToString());
    }
}
