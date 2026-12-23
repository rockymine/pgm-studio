using System.Reflection;
using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api;

/// <summary>The one list of rules: a row for each rule that states its own name, then one for each criterion.</summary>
public static class RuleList
{
    /// <summary>The assemblies that declare rule ids; naming a type of each loads it.</summary>
    public static readonly Assembly[] Declaring =
    [
        typeof(ObjectiveRules).Assembly, typeof(RoomFrameRules).Assembly, typeof(EditRules).Assembly,
        typeof(PgmStudio.Build.Recipe).Assembly, typeof(MapExportComposer).Assembly, typeof(RulesEndpoint).Assembly,
    ];

    /// <summary>Every id the studio declares, with what its constant states.</summary>
    public static readonly IReadOnlyDictionary<string, RuleDoc> ById =
        RuleCatalog.Read(Declaring).ToDictionary(rule => rule.Rule, StringComparer.Ordinal);

    private static readonly ILookup<string, Criterion> Citing =
        CriteriaCatalogue.All.Where(criterion => criterion.Alias is not null).ToLookup(criterion => criterion.Alias!, StringComparer.Ordinal);

    private static readonly IReadOnlyList<RuleDto> Unleveled =
        [.. ById.Values.Where(rule => rule.Name is not null).Select(Row), .. CriteriaCatalogue.All.Select(Row)];

    /// <summary>Every rule as this studio answers it, with the level a setting states.</summary>
    public static IEnumerable<RuleDto> Rows => Unleveled.Select(row =>
        RulePolicy.LevelOf(row.Rule) is { } level ? row with { Level = level.Level, LevelSource = level.Source } : row);

    private static RuleDto Row(RuleDoc rule)
    {
        var citing = Citing[rule.Rule].ToList();
        List<string> moments = [.. rule.RefusesAt ?? [], .. citing.SelectMany(RefusesAt)];
        return Declared(rule, new RuleDto(rule.Name!, rule.Group ?? "", Asks: rule.Asks,
            Verdict: rule.Category is null ? null : rule.Stops is not RuleStop.None ? Verdicts.Refusal
                : rule.Verdict ?? (citing.Count > 0 ? Verdicts.All.First(citing.Select(criterion => Verdicts.Of(criterion.Verdict)).Contains) : Verdicts.Complaint),
            Stops: rule.Stops is RuleStop.None ? null : rule.Stops,
            RefusesAt: moments.Count == 0 ? null : [.. RuleMoments.All.Where(moments.Contains)], Question: rule.Question));
    }

    private static RuleDto Row(Criterion criterion)
    {
        var rule = criterion.Alias is { } id ? ById[id] : null;
        var refuses = criterion.Verdict == Severity.Refusal;
        var row = new RuleDto(criterion.Name, criterion.Group, Asks: criterion.Asks, Verdict: Verdicts.Of(criterion.Verdict),
            Stops: !refuses ? null : rule is { Stops: not RuleStop.None } ? rule.Stops : RuleStop.Finish,
            RefusesAt: refuses ? RefusesAt(criterion) : null, Criterion: Measured(criterion));
        return rule is null ? row : Declared(rule, row);
    }

    private static RuleDto Declared(RuleDoc rule, RuleDto row) => row with
    {
        Rule = rule.Rule, Family = rule.Family, Owner = rule.Owner, Means = rule.Means, Fix = rule.Fix, Category = rule.Category,
        Concerns = rule.Concerns is { Count: > 0 } about ? about : null, KeptInMinimal = rule.KeptInMinimal,
    };

    private static string[] RefusesAt(Criterion criterion) =>
        criterion.Verdict == Severity.Refusal ? [RuleMoments.Stage, RuleMoments.Map] : [];

    private static CriterionDto Measured(Criterion criterion)
    {
        var read = CriteriaCatalogue.Measure(criterion);
        return new(criterion.Subject.Word ?? criterion.Subject.Kind.ToString().ToLowerInvariant(), criterion.Subject.Part, criterion.Against?.Word, criterion.Against?.Whose,
            criterion.Relation, read?.Measure, read?.Way, read?.Value, read?.Found,
            [.. criterion.Limits.Select(held => new LimitDto(held.Name, held.Low, held.High, held.Unit, held.Counts, held.Spoken))], criterion.Over?.ToString());
    }
}
