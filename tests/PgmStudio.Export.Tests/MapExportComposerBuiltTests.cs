using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The export over a world built from a ground that is not a sketch layout: the same gates and the
/// same composition, with no layout to read.</summary>
public sealed class MapExportComposerBuiltTests
{
    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", Point = new Pt(12.5, 5, 12.5), Yaw = 180 },
            new SpawnIntent { Team = "blue", Point = new Pt(-12.5, 5, -12.5), Yaw = 0 },
        ],
        Wools = [new WoolIntent
        {
            Owner = "blue", Color = "blue", Spawn = new Pt(0.5, 5, 0.5), Layer = "hall",
            Protection = [new Rect(-3, -3, 4, 4)], Doors = [StatedDoor.Centred(RoomEdge.PosX)],
        }],
        Observer = new ObserverIntent { Point = new Pt(0, 30, 0) },
    };

    [Test]
    public async Task A_world_built_on_a_stepwise_ground_composes_into_a_map_the_parser_reads()
    {
        var intent = Intent();
        var built = WorldBuilder.BuildOn(
            BuildGround.OfSteps(StepwiseFixture.Boxed(), [StepwiseFixture.Hall]), intent, BuildGroundTests.Options());
        var doc = new Dict { ["name"] = "boxed", ["version"] = "1.0.0" };

        var composed = MapExportComposer.ComposeBuilt(doc, built, intent);

        await Assert.That(composed.Refusal).IsNull();
        var parsed = MapParser.ParseXmlString(composed.Xml!);
        await Assert.That(parsed.Wools.Count).IsEqualTo(1);
        await Assert.That(parsed.Spawns.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_gamemode_PGM_cannot_load_refuses_over_a_built_world_too()
    {
        var intent = Intent();
        var built = WorldBuilder.BuildOn(
            BuildGround.OfSteps(StepwiseFixture.Boxed(), [StepwiseFixture.Hall]), intent, BuildGroundTests.Options());
        var doc = new Dict { ["name"] = "boxed", ["version"] = "1.0.0", ["gamemode"] = new List<object?> { "not-a-mode" } };

        await Assert.That(MapExportComposer.ComposeBuilt(doc, built, intent).Refusal).IsNotNull();
    }
}
