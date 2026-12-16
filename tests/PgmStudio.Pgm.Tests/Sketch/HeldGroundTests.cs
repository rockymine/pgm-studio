using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The held ground is laid before any standing shape, mesh or modifier: a held room and every part an
/// enclosure lays over its roof, the flat entry plate a place and the treads and cheek walls a structure, which the
/// mesh meets at their tops.</summary>
public sealed class HeldGroundTests
{
    // A mesh over the whole board, a peak past the lane's entry, and a lane entered from z 60 by a flight that
    // climbs 4 blocks to a flat entry plate with cheek walls beside it.
    private static string Board(string mode = "none") => $$"""
    {
      "setup": { "mirror_mode": "{{mode}}", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0,
            "vertices": [[40, 10], [130, 10], [130, 130], [40, 130]],
            "points": [[74.5, 14.5, 24], [100.5, 100.5, 14], [50.5, 120.5, 16]] },
          { "id": "lane", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8,
            "vertices": [[70, 60], [79, 60], [79, 100], [70, 100]],
            "entries": [{ "edge": 0, "width": 5, "rise": 4 }] }
        ],
        "groups": []
      } }]
    }
    """;

    [Test]
    public async Task An_entry_plate_is_a_place_and_its_treads_and_cheeks_a_structure_at_their_tops()
    {
        var board = Board();
        var entry = SketchRasterizer.Enclosures(board)[0].Entries.Single();
        var held = SketchRasterizer.HeldGround(SketchLayout.Stated(board))["ground"];

        await Assert.That(entry.Place.Count).IsGreaterThan(0);
        foreach (var (cell, top) in entry.Place)
            await Assert.That(held[cell]).IsEqualTo(new HeldCell(GroundHold.Place, top - 1));
        foreach (var (cell, top) in entry.Flight.Where(tread => !entry.Passage.ContainsKey(tread.Key)).Concat(entry.Cheeks))
            if (!entry.Place.ContainsKey(cell))
                await Assert.That(held[cell]).IsEqualTo(new HeldCell(GroundHold.Structure, top - 1));
    }

    [Test]
    [Arguments("none")]
    [Arguments("rot_180")]
    public async Task The_mesh_meets_an_entry_plate_at_a_step_a_player_walks(string mode)
    {
        var layout = SketchLayout.Stated(Board(mode));

        await Assert.That(SketchRasterizer.PlatesAtADrop(layout).ToList()).IsEmpty();
    }

    [Test]
    public async Task The_mesh_lays_no_held_cell()
    {
        var board = Board();
        var held = SketchRasterizer.HeldGround(SketchLayout.Stated(board))["ground"];
        var mesh = SketchRasterizer.GroundStages(board).Single(stage => stage.Step.Kind == BuildStepKinds.Mesh).Step;

        await Assert.That(mesh.Courses.Keys.Where(held.ContainsKey).ToList()).IsEmpty();
    }
}
