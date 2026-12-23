using System.Globalization;
using PgmStudio.Vocabulary;
using PgmStudio.Criteria;

namespace PgmStudio.Pgm.Tests;

/// <summary>A rule a criterion cites states the criterion's limit, in the words and rounding the rule texts use.</summary>
public sealed class RuleBandDriftTests
{
    /// <summary>How each rule states the limit: between both ends, or the most or the least alone, "times" where a ratio is not a count a team.</summary>
    private static readonly (string Criterion, string Rule, string Ends)[] Stated =
    [
        ("crossing count", "CT1", "most"),
        ("shared stepping stones", "CT4", "most"),
        ("team stepping stones", "CT13", "most"),
        ("team side cuts", "CT5", "most"),
        ("hole count", "CT8", "most"),
        ("shared attack way", "CT14", "most"),
        ("front line count", "FR4", "most"),
        ("front line width", "FR6", "most"),
        ("ground off ways", "LN5", "most"),
        ("lane width", "LN1", "between"),
        ("lane length", "LN2", "between"),
        ("wools apart", "WL7", "between"),
        ("wool from spawn", "WL13", "between"),
        ("wool spawn spread", "WL9", "most"),
        ("wool spawn ratio", "WL15", "most times"),
        ("wool from crossing", "WL10", "between"),
        ("spawn from crossing", "SP10", "least"),
        ("wool off crossing", "WL19", "least"),
        ("wool front balance", "WL16", "most"),
        ("wool crossing ratio", "WL17", "most times"),
        ("farthest wool from crossing", "WL18", "between"),
        ("front line narrow", "FR9", "least"),
        ("hole width", "LN6", "least"),
        ("team gap width", "CT12", "between"),
        ("void hop", "G5", "between"),
        ("corridor width", "G2", "least"),
        ("approach wall mouth", "ST8", "between"),
        ("wool off spawn", "WL2", "least"),
        ("middle zone off wool rooms", "BZ6", "least"),
        ("wool room front gap", "WL12", "least"),
        ("wool room home gap", "WL20", "least"),
        ("spawn front gap", "WL12", "least"),
        ("spawn home gap", "WL20", "least"),
        ("goal spawn ratio", "GO1", "between"),
        ("own goals apart", "GO2", "between"),
        ("opposing goals apart", "GO3", "between"),
        ("goal near own spawn", "GO4", "between"),
    ];

    // Their rules say the limit in a sentence of their own: a half, a third, as wide as it needs to be, never at a corner alone.
    private static readonly string[] Unstated = ["land meets by edge", "middle zone width", "middle zone length", "front line share"];

    private static readonly IReadOnlyList<Criterion> Citing = [.. LayoutCriteria.All, .. SpacingCriteria.Walks];

    [Test]
    public async Task Every_criterion_with_a_limit_is_stated()
    {
        await Assert.That(Citing.Where(criterion => criterion is { Alias: not null, Limits.Count: > 0 }).Select(criterion => criterion.Name))
            .IsEquivalentTo(Stated.Select(row => row.Criterion).Concat(Unstated));
    }

    [Test]
    public async Task Every_rule_states_the_limit_its_criterion_holds()
    {
        var means = RuleCatalog.Read([typeof(LayoutRules).Assembly]).ToDictionary(rule => rule.Rule, rule => rule.Means);
        var criteria = Citing.ToDictionary(criterion => criterion.Name);
        var drifted = new List<string>();

        foreach (var (name, rule, ends) in Stated)
        {
            var limit = criteria[name].Limits[0];
            if (ends == "most" && limit.Unit == MeasureUnit.Times) limit = limit with { Unit = MeasureUnit.Count };
            var expected = ends switch
            {
                "between" => $"between {Number(limit.Low, limit.Unit)} and {Edge(limit.High, limit.Unit)}",
                "least" => $"less than {Edge(limit.Low, limit.Unit)}",
                _ => $"more than {Edge(limit.High, limit.Unit)}",
            };
            if (criteria[name].Alias != rule || !means[rule].Contains(expected, StringComparison.Ordinal))
                drifted.Add($"{rule} ({name}) should say \"{expected}\": {means[rule]}");
        }

        await Assert.That(drifted).IsEmpty();
    }

    // A share is stated in percent, to the half; a ratio to two decimals; anything else as a whole number.
    private static string Number(double? edge, MeasureUnit unit) => unit switch
    {
        MeasureUnit.Share => (Math.Round(edge!.Value * 200) / 2).ToString("0.#", CultureInfo.InvariantCulture),
        MeasureUnit.Times => edge!.Value.ToString("0.##", CultureInfo.InvariantCulture),
        _ => Math.Floor(edge!.Value).ToString("0", CultureInfo.InvariantCulture),
    };

    private static string Edge(double? edge, MeasureUnit unit) => Number(edge, unit) + unit switch
    {
        MeasureUnit.Share => " percent",
        MeasureUnit.Times => " times",
        MeasureUnit.Blocks => edge == 1 ? " block" : " blocks",
        _ => "",
    };
}
