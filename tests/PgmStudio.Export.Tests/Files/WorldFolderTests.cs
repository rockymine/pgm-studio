using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

/// <summary>A built world written as the directory a server is handed.</summary>
public sealed class WorldFolderTests
{
    private const string Layout =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    private static MapIntent Intent() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = -20, Z = 0, Height = new Height.Absolute(1), Turn = 0 },
            new SpawnIntent { Team = "blue", X = 20, Z = 0, Height = new Height.Absolute(1), Turn = 180 },
        ],
    };

    [Test]
    public async Task The_folder_holds_the_xml_the_level_and_the_regions_with_their_sidecar()
    {
        var built = WorldBuilder.Build(Layout, Intent());
        var directory = Path.Combine(Path.GetTempPath(), "worldfolder_" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldFolder.Write(directory, "test", "<map/>", built, picture: null, writtenAtMs: 0);

            await Assert.That(File.ReadAllText(Path.Combine(directory, "map.xml"))).IsEqualTo("<map/>");
            await Assert.That(File.Exists(Path.Combine(directory, "level.dat"))).IsTrue();
            await Assert.That(File.Exists(Path.Combine(directory, "map.png"))).IsFalse();
            await Assert.That(Directory.GetFiles(Path.Combine(directory, "region"), "*.mca").Length).IsGreaterThan(0);
            await Assert.That(File.Exists(Path.Combine(directory, "region", "provenance.json"))).IsTrue();
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
