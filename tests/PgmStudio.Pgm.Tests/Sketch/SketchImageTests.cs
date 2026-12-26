using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>An image of a mirroring group is its drawn half column for column, under every symmetry mode and for
/// every kind of shape.</summary>
public sealed class SketchImageTests
{
    // The drawn part of a board, clear of every axis: a plate, and on it a road whose vertices stand at block
    // centres and which passes through a hill of ordinary ground, a tilted polygon, a circle, a standing pad, a
    // mound that stands by its frames alone and cuts the butte under it and, where asked, a mesh over the plate with a pit and a mound in the modifier stack.
    private const int Hill = 15;

    private const string Stack = """
        , "modifiers": [
          { "id": "pit", "op": "crater", "mask": { "areas": [ { "type": "ellipse", "center_x": 90.5, "center_z": 22.5, "radius": 5, "radius_z": 4 } ] },
            "floor": 6, "slope": 1 },
          { "id": "lift", "op": "mound", "mask": { "areas": [ { "type": "ellipse", "center_x": 58.5, "center_z": 20.5, "radius": 9, "radius_z": 7 } ] },
            "rise": 5 } ]
        """;

    private const string Land = """
        , { "id": "land", "type": "polygon", "operation": "add", "floor": 4,
            "vertices": [[30, 4], [120, 4], [120, 28], [30, 28]], "points": [[56.5, 22.5, 6], [90.5, 22.5, 9]] }
        """;

    private static string Board(string mode, bool sides, bool mesh = false) => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "rectangle", "operation": "add",
            "min_x": 30, "min_z": 4, "max_x": 120, "max_z": 28, "height": 5, "floor": 0 },
          { "id": "tilt", "type": "polygon", "operation": "add", "floor": 0,
            "vertices": [[32.5, 5.5], [40.5, 6.5], [41.5, 11.5], [33.5, 12.5]], "anchor_heights": [6, 9, 11, 7] },
          { "id": "knoll", "type":"ellipse", "operation": "add", "floor": 0, "height": 8,
            "center_x": 36.5, "center_z": 21.5, "radius": 3.5 },
          { "id": "hill", "type":"ellipse", "operation": "add", "floor": 0, "height": {{Hill}},
            "center_x": 67.5, "center_z": 15.5, "radius": 6.5 },
          { "id": "pad", "type": "rectangle", "operation": "add", "height_mode": "raise",
            "min_x": 44, "min_z": 20, "max_x": 48, "max_z": 24, "height": 2, "floor": 0 },
          { "id": "road", "type": "polyline", "operation": "add", {{(sides ? "" : """ "height_mode": "level", """)}} "radius": 1.5, "floor": 0,
            "vertices": [[50.5, 8.5], [62.5, 16.5], [72.5, 14.5], [80.5, 20.5]],
            "anchor_heights": [7, 8, 9, 9], "stroke_seed": 11
            {{(sides ? """, "sides": { "left": { "setback": [3, 5], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [1, 3] } }""" : "")}} },
          { "id": "path", "type": "polyline", "operation": "add", "radius": 1.5, "floor": 0, "height": 6,
            "vertices": [[86.5, 6.5], [86.5, 14.5], [94.5, 14.5]] },
          { "id": "butte", "type": "rectangle", "operation": "add",
            "min_x": 100, "min_z": 8, "max_x": 116, "max_z": 24, "height": {{Hill}}, "floor": 0 },
          { "id": "mound", "type": "polygon", "operation": "add", "floor": 4,
            "vertices": [[98, 6], [118, 6], [118, 26], [98, 26]], "anchor_heights": [2, 2, 2, 2],
            "frames": [
              [[102.5, 10.5, 8], [113.5, 10.5, 8], [113.5, 21.5, 8], [102.5, 21.5, 8]],
              [[106.5, 14.5, 12], [109.5, 14.5, 12], [109.5, 17.5, 12], [106.5, 17.5, 12]] ] }
          {{(mesh ? Land : "")}}
        ],
        "groups": [ { "id": "part", "mirrors": true,
                      "shapeIds": ["plate", "tilt", "knoll", "hill", "pad", "road", "path", "butte", "mound", "land"] } ]
      } }]
      {{(mesh ? Stack : "")}}
    }
    """;

    private static Dictionary<Column, int> Tops(string mode, bool sides, bool mesh = false)
    {
        var tops = new Dictionary<Column, int>();
        foreach (var column in SketchRasterizer.RasterizeColumns(Board(mode, sides, mesh)))
            if (!tops.TryGetValue(column.Cell, out var held) || column.YTop > held) tops[column.Cell] = column.YTop;
        return tops;
    }

    [Test]
    public async Task The_roads_sides_cut_the_hill_it_passes_through()
    {
        var (with, without) = (Tops("rot_180", sides: true), Tops("rot_180", sides: false));

        var cut = with.Where(column => column.Value < without[column.Key]).ToList();
        await Assert.That(cut.Count).IsGreaterThan(40);
        await Assert.That(cut.All(column => without[column.Key] == Hill)).IsTrue();
        // The road climbs to 9 and its sides stand 4 over it at most.
        await Assert.That(cut.All(column => column.Value <= 9 + 4)).IsTrue();
    }

    [Test]
    public async Task The_mound_cuts_the_butte_under_it() =>
        await Assert.That(Tops("rot_180", sides: false)[(101, 9)]).IsLessThan(Hill);

    [Test]
    [MatrixDataSource]
    public async Task Every_column_stands_as_its_image_does(
        [Matrix("rot_180", "rot_90", "mirror_x", "mirror_z", "mirror_d1", "mirror_d2")] string mode,
        [Matrix(true, false)] bool sides, [Matrix(true, false)] bool mesh)
    {
        var tops = Tops(mode, sides, mesh);
        if (mesh)
        {
            var plain = Tops(mode, sides);
            await Assert.That(tops.Count(column => column.Value != plain[column.Key])).IsGreaterThan(100);
        }

        var unlike = new List<string>();
        foreach (var axis in FoldModes.Asked(mode).Turns())
            foreach (var (cell, top) in tops)
            {
                var image = axis.CellAbout(cell.X, cell.Z, 0, 0);
                if (!tops.TryGetValue(image, out var imageTop) || imageTop != top)
                    unlike.Add($"{cell} {top} -> {axis} {image} {(tops.ContainsKey(image) ? imageTop : -1)}");
            }

        await Assert.That(tops.Count).IsGreaterThan(2000);
        await Assert.That(unlike).IsEmpty();
    }
}
