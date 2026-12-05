using PgmStudio.Analysis.Playability;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>The world a layout with an enclosure builds: the hall's air over the floor, the void open to y 0, the
/// surround and the roof solid round them, and no finding of the ground or of the void under the roof.</summary>
public sealed class EnclosureWorldTests
{
    // A lane 9 wide whose top is 8, entered through its edge along z 20, under land 12 thick on a half-turn board.
    private const string Board = """
    {
      "setup": { "mirror_mode": "rot_180", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "height": 12,
            "vertices": [[-30, 4], [30, 4], [30, 70], [-30, 70]] },
          { "id": "lane", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8,
            "vertices": [[-4, 20], [5, 20], [5, 50], [-4, 50]], "entries": [{ "edge": 0, "width": 5 }] }
        ],
        "groups": []
      } }]
    }
    """;

    [Test]
    public async Task The_hall_is_air_over_its_floor_and_its_void_is_open_to_the_bottom()
    {
        var built = WorldBuilder.Build(Board, new MapIntent(), stopAfter: "ground");
        var world = built.World;

        await Assert.That(built.Enclosures!.Count).IsEqualTo(2);
        foreach (var enclosure in built.Enclosures)
        {
            foreach (var (cell, top) in enclosure.Floor)
            {
                await Assert.That(world.GetBlock(cell.X, top - 1, cell.Z).Id).IsNotEqualTo(Blocks.Air);
                for (var y = top; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
                await Assert.That(world.GetBlock(cell.X, enclosure.RoofY, cell.Z).Id).IsNotEqualTo(Blocks.Air);
            }
            foreach (var cell in enclosure.Void)
                for (var y = 0; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
            foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
                for (var y = 0; y <= enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsNotEqualTo(Blocks.Air);
            foreach (var entry in enclosure.Entries)
                foreach (var (cell, top) in entry.Passage)
                    for (var y = top; y < enclosure.RoofY; y++)
                        await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id == Blocks.Air).IsEqualTo(y < entry.LipFloorY);
        }
    }

    [Test]
    public async Task The_ground_stages_and_the_void_under_the_roof_raise_no_finding()
    {
        var built = WorldBuilder.Build(Board, new MapIntent(), stopAfter: "ground");

        await Assert.That(built.Declines.Select(finding => finding.Message)).IsEmpty();
        await Assert.That(WorldChecks.GroundOverTheVoidIsMarked(built).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(WorldChecks.BedrockLiesUnderGround(built).Select(finding => finding.Message)).IsEmpty();
    }

    [Test]
    public async Task Ground_over_the_void_outside_an_enclosure_is_still_named()
    {
        var floating = Board.Replace("\"groups\": []", "\"groups\": []\n } }, { \"id\": \"isle\", \"base_y\": 40, \"layout\": { \"shapes\": ["
            + "{ \"id\": \"deck\", \"type\": \"polygon\", \"operation\": \"add\", \"floor\": 0, \"height\": 2, "
            + "\"vertices\": [[40, 40], [44, 40], [44, 44], [40, 44]] }], \"groups\": []");
        var built = WorldBuilder.Build(floating, new MapIntent(), stopAfter: "ground");

        await Assert.That(WorldChecks.GroundOverTheVoidIsMarked(built).Select(finding => finding.Rule))
            .IsEquivalentTo([EditZoneRules.UnmarkedIsland]);
    }
}
