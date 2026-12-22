using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Painting;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Build.Sketch;

/// <summary>The export over a world already built: the same gates and the same composition, with no layout to
/// read.</summary>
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
            Owner = "blue", Color = "blue", Spawn = new Pt(0.5, 5, 0.5),
            Protection = [new Rectangle(-3, -3, 4, 4)], Doors = [StatedDoor.Centred(Side.East)],
        }],
        Observer = new ObserverIntent { Point = new Pt(0, 30, 0) },
    };

    // A plate four high, 40 blocks a side.
    private const string Plate =
        """
        {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":4}],
         "groups":[]} }]}
        """;

    private static BuildOptions Options() => new(
        RoomStyleScope.StylesOf((SketchLayout?)null), Fold.None,
        (_, _, _) => new CellPaint(TerrainTheme.Default), [], [], [], null, null, ChestLoadouts.Seeded);

    [Test]
    public async Task A_world_built_on_a_ground_composes_into_a_map_the_parser_reads()
    {
        var intent = Intent();
        var built = WorldBuilder.BuildOn(
            BuildGround.OfSketch(Plate), intent, Options());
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
            BuildGround.OfSketch(Plate), intent, Options());
        var doc = new Dict { ["name"] = "boxed", ["version"] = "1.0.0", ["gamemode"] = new List<object?> { "not-a-mode" } };

        await Assert.That(MapExportComposer.ComposeBuilt(doc, built, intent).Refusal).IsNotNull();
    }
}
