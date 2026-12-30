using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>The rule that lets a spawn's ore be broken decides before the build rule does.</summary>
public sealed class SpawnOreOrderTests
{
    private static MapIntent Intent(BuildIntent build) => new()
    {
        Meta = new MetaIntent { Name = "Test Map" },
        Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red-team", X = 100, Z = 50, Height = new Height.Absolute(12), Protection = [new Rectangle(90, 40, 110, 60)] },
            new SpawnIntent { Team = "blue-team", X = -100, Z = -50, Height = new Height.Absolute(12), Protection = [new Rectangle(-110, -60, -90, -40)] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(60) },
        Build = build,
    };

    private static Dict Written(BuildIntent build)
    {
        var intent = Intent(build);
        var doc = new Dict();
        IntentGenerator.Apply(doc, intent);
        var xml = MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null,
            resources: [("iron_block", 100, 8, 50)]);
        return Serializer.ToDict(MapParser.ParseXmlString(xml));
    }

    private static bool? Breaks(Dict doc, string material) =>
        Editability.Lets(doc, new Column(95, 45), isVoid: false, place: false, material);

    [Test]
    public async Task A_map_without_a_build_zone_keeps_the_spawn_wall_and_gives_up_its_iron()
    {
        var doc = Written(new BuildIntent { MaxHeight = 30, Mode = BuildModes.Void });

        await Assert.That(Breaks(doc, "stone")).IsFalse();
        await Assert.That(Breaks(doc, "iron block")).IsTrue();
    }

    [Test]
    public async Task A_map_with_a_build_zone_keeps_the_spawn_wall_and_gives_up_its_iron()
    {
        var doc = Written(new BuildIntent { MaxHeight = 30, Mode = BuildModes.Void, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)] });

        await Assert.That(Breaks(doc, "stone")).IsFalse();
        await Assert.That(Breaks(doc, "iron block")).IsTrue();
    }

    [Test]
    public async Task A_map_nobody_may_edit_still_gives_up_the_iron_of_its_spawns()
    {
        var doc = Written(new BuildIntent { MaxHeight = 30, Mode = BuildModes.Never });

        await Assert.That(Breaks(doc, "stone")).IsFalse();
        await Assert.That(Breaks(doc, "iron block")).IsTrue();
    }

    [Test]
    public async Task A_map_built_of_named_blocks_places_none_in_a_spawn()
    {
        var doc = Written(new BuildIntent { MaxHeight = 30, Mode = BuildModes.Only, Materials = ["wood"] });

        await Assert.That(Editability.Lets(doc, new Column(95, 45), isVoid: false, place: true, "wood")).IsFalse();
        await Assert.That(Breaks(doc, "wood")).IsFalse();
        await Assert.That(Breaks(doc, "iron block")).IsTrue();
    }
}
