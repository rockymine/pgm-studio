using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>The one runner: checks are found by their station and asked of what they read.</summary>
public sealed class ChecksTests
{
    private const string Layout =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    private static MapIntent Intent(bool blueSpawns) => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = blueSpawns
            ? [new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0) }, new SpawnIntent { Team = "blue", Point = new Pt(20, 1, 0), Yaw = 180 }]
            : [new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0) }],
        Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10) }],
    };

    [Test]
    public async Task A_world_check_is_registered_at_its_station_and_nowhere_else()
    {
        await Assert.That(Checks.At(CheckStation.World)).Contains("WorldChecks.ObjectivesFloat");
        await Assert.That(Checks.At(CheckStation.Document)).DoesNotContain("WorldChecks.ObjectivesFloat");
    }

    [Test]
    public async Task The_document_station_asks_its_checks_in_the_order_the_findings_read_lists_them()
    {
        await Assert.That(Checks.At(CheckStation.Document)).IsEquivalentTo(new[]
        {
            "DocumentChecks.Pieces", "DocumentChecks.BoardPlay", "DocumentChecks.Rooms",
            "DocumentChecks.Measures", "DocumentChecks.Materials", "DocumentChecks.Finish",
            "TerrainThemeScope.HeldToNothing",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_world_station_names_the_first_gate_that_refuses()
    {
        var gates = Checks.Each(CheckStation.World, WorldBuilder.Build(Layout, Intent(blueSpawns: true))).Select(asked => asked.Gate);
        await Assert.That(gates).IsEquivalentTo(new[] { "objective placement", "objectives do not float",
                                                "a monument has its platform",
                                                "bedrock lies under ground", "ground over the void is marked",
                                                "a building or a boulder stands whole", "an underground section is enclosed in bedrock" },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_built_wool_whose_capturer_has_no_spawn_room_is_complained_of_by_the_composed_map()
    {
        var raised = ComposedOf(WorldBuilder.Build(Layout, Intent(blueSpawns: false)));

        var monument = raised.Single(finding => finding.Rule == ObjectiveRules.WoolCapturers);
        await Assert.That(monument.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(monument.Message).Contains("red wool has no monument");
    }

    [Test]
    public async Task A_built_wool_every_capturer_can_bring_home_raises_no_OB34()
    {
        var raised = ComposedOf(WorldBuilder.Build(Layout, Intent(blueSpawns: true)));
        await Assert.That(raised.Any(finding => finding.Rule == ObjectiveRules.WoolCapturers)).IsFalse();
    }

    [Test]
    public async Task Every_tree_a_build_lays_keeps_every_tree_limit_on_the_finished_map()
    {
        var layout = Layout.Replace("\"height\":1", "\"height\":8").TrimEnd()[..^1] + ",\"dressing\":{\"props\":["
            + string.Join(",", Enumerable.Range(0, 10).SelectMany(i => Enumerable.Range(0, 10).Select(j =>
                $"{{\"kind\":\"tree\",\"id\":\"t{i}-{j}\",\"x\":{-30 + 3 * i},\"z\":{-30 + 3 * j},\"seed\":{i * 10 + j}}}")))
            + "]}}";
        var built = WorldBuilder.Build(layout, Intent(blueSpawns: true));

        await Assert.That(built.Dressing.Trees).IsGreaterThan(10);
        var asked = CriteriaCatalogue.Judge(new Measures.Space(built.Provenance, built.World, Regions: built.Regions), TreeCriteria.All);
        await Assert.That(asked.Where(fault => !fault.Met && fault.Criterion.Verdict == Severity.Decline)).IsEmpty();
    }

    /// <summary>The Xml station over the document a built board composes, as the export asks it.</summary>
    private static Findings ComposedOf(BuiltWorld built)
    {
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return Checks.Run(CheckStation.Xml, new ComposedMap(doc, built.Standing, Authored: true));
    }

    [Test]
    public async Task A_snowy_dressed_build_lays_snow_and_meets_every_snow_criterion()
    {
        var layout = Layout.Replace("\"height\":1", "\"height\":8").TrimEnd()[..^1]
            + ",\"themes\":{\"cold\":{\"snow\":{\"depth\":3}}},\"mapTheme\":\"cold\",\"dressing\":{\"props\":["
            + string.Join(",", Enumerable.Range(0, 6).Select(i => $"{{\"kind\":\"tree\",\"id\":\"t{i}\",\"x\":{-25 + 9 * i},\"z\":5,\"seed\":{i}}}"))
            + "]}}";
        var built = WorldBuilder.Build(layout, Intent(blueSpawns: true));

        var snowy = built.Surface.Count(entry =>
            built.World.GetBlock(entry.Key.X, entry.Value, entry.Key.Z).Id == Minecraft.Palette.Blocks.SnowLayer);
        await Assert.That(built.Dressing.Trees).IsGreaterThan(0);
        await Assert.That(snowy).IsGreaterThan(built.Surface.Count / 2);
        var judged = CriteriaCatalogue.Judge(new Measures.Space(built.Provenance, built.World, Surface: built.Surface), SurfaceCriteria.SnowCarried, SurfaceCriteria.SnowShallow);
        await Assert.That(judged.Select(judgement => judgement.Criterion).Distinct().Count()).IsEqualTo(2);
        await Assert.That(judged.Where(judgement => !judgement.Met)).IsEmpty();
    }
}
