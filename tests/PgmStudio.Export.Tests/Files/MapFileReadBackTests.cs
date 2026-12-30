using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>A written map file is read again, and what it lost or changed is the studio's fault.</summary>
public sealed class MapFileReadBackTests
{
    private static MapIntent Intent() => new()
    {
        Meta = new MetaIntent { Name = "Test Map" },
        Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red-team", X = 100, Z = 50, Height = new Height.Absolute(12), Protection = [new Rectangle(90, 40, 110, 60)] },
            new SpawnIntent { Team = "blue-team", X = -100, Z = -50, Height = new Height.Absolute(12), Protection = [new Rectangle(-110, -60, -90, -40)] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(60) },
        Build = new BuildIntent { MaxHeight = 30, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)] },
        Wools =
        [
            new WoolIntent { Owner = "red-team", Protection = [new Rectangle(95, 45, 105, 55)], Spawn = WoolSpawnIntent.At(new Pt(100.5, 13, 50.5)),
                Monuments = [new MonumentIntent { Team = "blue-team", Location = new(-100, 13, -50) }] },
        ],
    };

    private static MapIntent Bare() => Intent() with { Build = null, Wools = [], Spawns = [.. Intent().Spawns.Select(spawn => spawn with { Protection = [] })] };

    private static string Written(MapIntent intent)
    {
        var doc = new Dict();
        IntentGenerator.Apply(doc, intent);
        return MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null, resources: []);
    }

    [Test]
    public async Task A_written_file_reads_back_with_every_region_the_settings_state()
    {
        await Assert.That(MapFileReadBack.Fault(Written(Intent()), Standing.Stated(Intent()))).IsNull();
        await Assert.That(MapFileReadBack.Fault(Written(Bare()), Standing.Stated(Bare()))).IsNull();
    }

    [Test]
    public async Task A_map_nobody_builds_on_states_an_area_the_file_leaves_out()
    {
        foreach (var mode in new[] { BuildModes.Never, BuildModes.Only })
        {
            var closed = Intent() with { Build = Intent().Build! with { Mode = mode } };
            await Assert.That(MapFileReadBack.Fault(Written(closed), Standing.Stated(closed))).IsNull();
        }
    }

    [Test]
    public async Task A_file_that_lost_its_regions_is_a_studio_fault_naming_them()
    {
        var fault = MapFileReadBack.Fault(Written(Bare()), Standing.Stated(Intent()));

        await Assert.That(fault!.Status).IsEqualTo(500);
        await Assert.That(fault.Findings.Single().Rule).IsEqualTo(RequestRules.Unhandled);
        await Assert.That(fault.Findings.Single().Message).Contains("spawn protection, wool rooms, build areas");
    }

    [Test]
    public async Task A_file_that_cannot_be_read_is_a_studio_fault_saying_why()
    {
        var fault = MapFileReadBack.Fault("<map><teams></map>", null);

        await Assert.That(fault!.Status).IsEqualTo(500);
        await Assert.That(fault.Findings.Single().Message).Contains("can't be read");
    }
}
