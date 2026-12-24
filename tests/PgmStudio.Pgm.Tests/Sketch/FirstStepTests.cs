using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The first steps lay a held room and an enclosure's entry on the drawn ground, and the mesh meets them at their tops.</summary>
public sealed class FirstStepTests
{
    // A mesh over the whole board, a peak past the lane's entry, and a lane entered from z 60 by a flight that
    // climbs 4 blocks to a flat entry plate with cheek walls beside it.
    private static string Board(string mode = "none") => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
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
    public async Task The_entry_plate_and_the_treads_are_laid_at_their_tops_before_any_standing_shape()
    {
        var board = Board();
        var entry = SketchRasterizer.Enclosures(board)[0].Entries.Single();
        var history = SketchRasterizer.GroundHistory(board).ToList();
        var plates = history.FindIndex(step => step.Part == StampParts.Plates);
        var treads = history.FindIndex(step => step.Part == StampParts.Treads);
        var mesh = history.FindIndex(step => step.Kind == GroundKinds.Mesh);

        await Assert.That(entry.Place.Count).IsGreaterThan(0);
        await Assert.That(history[plates].Hold).IsEqualTo(GroundHold.Place);
        await Assert.That(history[treads].Hold).IsEqualTo(GroundHold.Structure);
        await Assert.That(plates < mesh && treads < mesh).IsTrue();
        await Assert.That(history[plates].Courses.Keys.All(entry.Place.ContainsKey)).IsTrue();
    }

    [Test]
    [Arguments("none")]
    [Arguments("rot_180")]
    public async Task The_mesh_meets_an_entry_plate_at_a_step_a_player_walks(string mode)
    {
        var layout = SketchLayout.Stated(Board(mode));
        var tops = SketchRasterizer.RasterizeColumns(layout!.ToJson()).GroupBy(run => run.Cell).ToDictionary(runs => runs.Key, runs => runs.Max(run => run.YTop));

        foreach (var entry in SketchRasterizer.Enclosures(layout!.ToJson()).SelectMany(enclosure => enclosure.Entries))
        {
            var own = Columns.Of(entry.Place.Keys.Concat(entry.Flight.Keys).Concat(entry.Cheeks.Keys).Select(cell => (Column)cell));
            var steps = BlockEdge.Leaving(entry.Place.Keys.Select(cell => (Column)cell), own.Contains).Select(edge => Step.Across(edge, tops)).OfType<int>().ToList();
            await Assert.That(steps.Count).IsGreaterThan(0);
            await Assert.That(steps.All(Step.IsWalked)).IsTrue();
        }
    }

    [Test]
    public async Task The_mesh_lays_no_cell_the_entry_holds()
    {
        var board = Board();
        var entry = SketchRasterizer.Enclosures(board)[0].Entries.Single();
        var held = entry.Place.Keys.Concat(entry.Flight.Keys.Where(cell => !entry.Passage.ContainsKey(cell))).Concat(entry.Cheeks.Keys).ToHashSet();
        var mesh = SketchRasterizer.GroundStages(board).Single(stage => stage.Step.Kind == GroundKinds.Mesh).Step;

        await Assert.That(mesh.Courses.Keys.Where(held.Contains).ToList()).IsEmpty();
    }
}
