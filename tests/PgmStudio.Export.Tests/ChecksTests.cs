using PgmStudio.Domain;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The one runner: checks are found by their station and asked of what they read.</summary>
public sealed class ChecksTests
{
    private const string Layout =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"base_height":1}],"groups":[]} }]}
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
        await Assert.That(Checks.At(CheckStation.World)).Contains("WorldChecks.EveryWoolHasItsMonuments");
        await Assert.That(Checks.At(CheckStation.Document)).DoesNotContain("WorldChecks.EveryWoolHasItsMonuments");
    }

    [Test]
    public async Task The_document_station_asks_its_checks_in_the_order_the_findings_read_lists_them()
    {
        await Assert.That(Checks.At(CheckStation.Document)).IsEquivalentTo(new[]
        {
            "DocumentChecks.Pieces", "DocumentChecks.BoardPlay", "DocumentChecks.Rooms",
            "DocumentChecks.Measures", "DocumentChecks.Materials", "DocumentChecks.Finish",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_world_station_names_the_first_gate_that_refuses()
    {
        var gates = Checks.Each(CheckStation.World, WorldBuilder.Build(Layout, Intent(blueSpawns: true))).Select(asked => asked.Gate);
        await Assert.That(gates).IsEquivalentTo(new[] { "objective placement", "objectives do not float", "the built world fails a check" },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_wool_whose_capturer_has_no_spawn_room_is_told_it_has_no_monument_for_them()
    {
        var raised = Checks.Run(CheckStation.World, WorldBuilder.Build(Layout, Intent(blueSpawns: false)));

        var monument = raised.Single(finding => finding.Rule == ObjectiveRules.WoolCapturers);
        await Assert.That(monument.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(monument.Message).Contains("no monument for blue");
    }

    [Test]
    public async Task A_wool_every_capturer_can_bring_home_raises_nothing()
    {
        var raised = Checks.Run(CheckStation.World, WorldBuilder.Build(Layout, Intent(blueSpawns: true)));
        await Assert.That(raised.Any(finding => finding.Rule == ObjectiveRules.WoolCapturers)).IsFalse();
    }
}
