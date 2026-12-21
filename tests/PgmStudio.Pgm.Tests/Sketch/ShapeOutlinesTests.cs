using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>Every shape of a sketch is listed with the columns it covers, once as drawn and once for each symmetry
/// image its group is copied onto.</summary>
public sealed class ShapeOutlinesTests
{
    private static string Board(bool mirrors) => $$"""
    {
      "setup": { "mirror_mode": "rot_180", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "rectangle", "operation": "add", "floor": 0,
            "min_x": 4, "max_x": 14, "min_z": 2, "max_z": 8 },
          { "id": "pond", "type": "rectangle", "operation": "subtract",
            "min_x": 6, "max_x": 8, "min_z": 4, "max_z": 6 }
        ],
        "groups": [{ "id": "home", "mirrors": {{(mirrors ? "true" : "false")}}, "shapeIds": ["land", "pond"] }]
      } }]
    }
    """;

    [Test]
    public async Task A_mirrored_group_lists_each_shape_and_its_image()
    {
        var outlines = SketchRasterizer.ShapeOutlines(SketchLayout.Parse(Board(mirrors: true)));

        await Assert.That(outlines.Count).IsEqualTo(4);
        var land = outlines.Where(outline => outline.Shape == "land").ToList();
        await Assert.That(land.Count).IsEqualTo(2);
        await Assert.That(land[0].Columns.Count).IsEqualTo(land[1].Columns.Count);
        await Assert.That(land[1].Columns.Contains(-5, -3)).IsTrue();
        await Assert.That(outlines.Single(outline => outline.Shape == "pond" && outline.Columns.Contains(6, 4)).Operation)
            .IsEqualTo(Vocabulary.ShapeOperations.Subtract);
    }

    [Test]
    public async Task A_group_that_does_not_mirror_lists_each_shape_once()
    {
        var outlines = SketchRasterizer.ShapeOutlines(SketchLayout.Parse(Board(mirrors: false)));

        await Assert.That(outlines.Select(outline => outline.Shape)).IsEquivalentTo(["land", "pond"]);
    }
}
