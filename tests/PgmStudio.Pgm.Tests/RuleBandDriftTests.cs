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
        ("crossingCount", "CT1", "most"),
        ("sharedSteppingStones", "CT4", "most"),
        ("teamSteppingStones", "CT13", "most"),
        ("teamSideCuts", "CT5", "most"),
        ("holeCount", "CT8", "most"),
        ("sharedAttackWay", "CT14", "most"),
        ("frontLineCount", "FR4", "most"),
        ("frontLineWidth", "FR6", "most"),
        ("groundOffWays", "LN5", "most"),
        ("laneWidth", "LN1", "between"),
        ("laneLength", "LN2", "between"),
        ("woolsApart", "WL7", "between"),
        ("woolFromSpawn", "WL13", "between"),
        ("woolSpawnSpread", "WL9", "most"),
        ("woolSpawnRatio", "WL15", "most times"),
        ("woolFromCrossing", "WL10", "between"),
        ("spawnFromCrossing", "SP10", "least"),
        ("woolOffCrossing", "WL19", "least"),
        ("woolFrontBalance", "WL16", "most"),
        ("woolCrossingRatio", "WL17", "most times"),
        ("farthestWoolFromCrossing", "WL18", "between"),
        ("frontLineNarrow", "FR9", "least"),
        ("holeWidth", "LN6", "least"),
        ("teamGapWidth", "CT12", "between"),
        ("voidHop", "G5", "between"),
        ("corridorWidth", "G2", "least"),
        ("approachWallMouth", "ST8", "between"),
        ("woolOffSpawn", "WL2", "least"),
        ("middleZoneOffWoolRooms", "BZ6", "least"),
        ("woolRoomFrontGap", "WL12", "least"),
        ("woolRoomHomeGap", "WL20", "least"),
        ("spawnFrontGap", "WL12", "least"),
        ("spawnHomeGap", "WL20", "least"),
        ("goalSpawnRatio", "GO1", "between"),
        ("ownGoalsApart", "GO2", "between"),
        ("opposingGoalsApart", "GO3", "between"),
        ("goalNearOwnSpawn", "GO4", "between"),
    ];

    // Their rules say the limit in a sentence of their own: a half, a third, as wide as it needs to be, never at a corner alone.
    private static readonly string[] Unstated = ["landMeetsByEdge", "middleZoneWidth", "middleZoneLength", "frontLineShare"];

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
