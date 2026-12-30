using PgmStudio.World;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The export over a world already built: the same gates and the same composition, with no layout to
/// read.</summary>
public sealed class MapExportBuiltTests
{
    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = 12.5, Z = 12.5, Height = new Height.Absolute(5), Turn = 180 },
            new SpawnIntent { Team = "blue", X = -12.5, Z = -12.5, Height = new Height.Absolute(5), Turn = 0 },
        ],
        Wools = [new WoolIntent
        {
            Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(0.5, 5, 0.5)),
            Protection = [new Rectangle(-3, -3, 4, 4)], Doors = [StatedDoor.Centred(Side.East)],
        }],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(30) },
    };

    // A plate four high, 40 blocks a side.
    private const string Plate =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":4}],
         "groups":[]} }]}
        """;

    private static BuildOptions Options() => new(
        RoomShells.BuiltIn,
        MapPaint.Plain, [], [], [], null, null, PgmStudio.Build.Recipes.Chests.ChestLoadouts.Seeded);

    [Test]
    public async Task A_world_built_on_a_ground_composes_into_a_map_the_parser_reads()
    {
        var intent = Intent();
        var built = WorldBuilder.BuildOn(PieceReader.Read(intent, Options(), BuildGround.OfSketch(Plate)));
        var doc = new Dict { ["name"] = "boxed", ["version"] = "1.0.0" };

        var composed = MapExport.WriteBuilt(doc, built, intent);

        await Assert.That(composed.Refusal).IsNull();
        var parsed = MapParser.ParseXmlString(composed.Xml!);
        await Assert.That(parsed.Wools.Count).IsEqualTo(1);
        await Assert.That(parsed.Spawns.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_gamemode_PGM_cannot_load_refuses_over_a_built_world_too()
    {
        var intent = Intent();
        var built = WorldBuilder.BuildOn(PieceReader.Read(intent, Options(), BuildGround.OfSketch(Plate)));
        var doc = new Dict { ["name"] = "boxed", ["version"] = "1.0.0", ["gamemode"] = new List<object?> { "not-a-mode" } };

        await Assert.That(MapExport.WriteBuilt(doc, built, intent).Refusal).IsNotNull();
    }
}
