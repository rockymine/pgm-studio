using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Solve;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A shape stating <c>frames</c> covers its own outline and has the loft through its frames for its
/// top, on the drawn half and on every image.</summary>
public sealed class SketchFramesTests
{
    private const int Floor = 4;

    // A mound on the drawn half of a half-turn board: its outline two courses thick, a ring eight thick inside it
    // and a ring twelve thick inside that, every stated point at the centre of a block.
    private static string Mound(bool grouped, bool frames = true) => $$"""
    {
      "symmetry": { "mode": "rot_180", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "mound", "type": "polygon", "operation": "add", "floor": {{Floor}},
            "vertices": [[10, -12], [34, -12], [34, 12], [10, 12]], "anchor_heights": [2, 2, 2, 2]
            {{(frames ? """
            , "frames": [
              [[16.5, -6.5, 8], [28.5, -6.5, 8], [28.5, 5.5, 8], [16.5, 5.5, 8]],
              [[20.5, -2.5, 12], [24.5, -2.5, 12], [24.5, 1.5, 12], [20.5, 1.5, 12]] ]
            """ : "")}} }
        ],
        "groups": [ {{(grouped ? """{ "id": "half", "mirrors": true, "shapeIds": ["mound"] }""" : "")}} ]
      } }]
    }
    """;

    private static Dictionary<Column, int> Tops(string layoutJson)
    {
        var tops = new Dictionary<Column, int>();
        foreach (var column in SketchRasterizer.RasterizeColumns(layoutJson))
            if (!tops.TryGetValue(column.Cell, out var held) || column.YTop > held) tops[column.Cell] = column.YTop;
        return tops;
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_surface_runs_through_every_stated_point_and_covers_the_outline(bool grouped)
    {
        var tops = Tops(Mound(grouped));
        var outline = Tops(Mound(grouped, frames: false));

        await Assert.That(tops.Keys.ToHashSet().SetEquals(outline.Keys)).IsTrue();
        foreach (var (x, z, thickness) in new[] { (16, -7, 8), (28, -7, 8), (28, 5, 8), (16, 5, 8), (20, -3, 12), (24, 1, 12) })
            await Assert.That(tops[(x, z)]).IsEqualTo(Floor + thickness);
        // Inside the last ring no sample falls: the columns there read the ring's own height.
        await Assert.That(tops[(22, -1)]).IsEqualTo(Floor + 12);
        await Assert.That(tops.Values.Max()).IsLessThanOrEqualTo(Floor + 13);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task An_image_holds_the_columns_of_the_drawn_half(bool grouped)
    {
        var tops = Tops(Mound(grouped));

        await Assert.That(tops.Count).IsGreaterThan(1000);
        foreach (var (cell, top) in tops)
            await Assert.That(tops[new Fold(FoldMode.Rot180).ImageCell(cell.X, cell.Z, 1)]).IsEqualTo(top);
    }

    [Test]
    public async Task A_shape_standing_by_its_frames_is_a_stage_and_the_cut_before_it_lays_its_outline()
    {
        var board = Mound(grouped: true);
        var stages = SketchRasterizer.GroundHistory(board).Select(made => made.Name).ToList();

        await Assert.That(stages).IsEquivalentTo([.. new[] { "shapes", "shape:mound" }, .. GroundFixes.Stages]);
        var before = UnfixedGround.Tops(StagedGround.After(board, "shapes").Columns);
        await Assert.That(before.Keys.ToHashSet().SetEquals(Tops(board).Keys)).IsTrue();
        await Assert.That(before.Values.Distinct().ToList()).IsEquivalentTo(new[] { Floor + 1 });
    }

    // A pad across the centre of a board, stated on one side of it: a line along the centre line five thick and a
    // line six blocks out seven thick. `turn` states the centre line's points their own images in reverse (a
    // half-turn), or each its own image (a mirror).
    private static string Middle(bool turn) => $$"""
    {
      "symmetry": { "mode": "{{(turn ? "rot_180" : "mirror_z")}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "middle", "type": "polyline", "operation": "add", "floor": {{Floor}}, "radius": 6,
            "vertices": [[-8, 0], [0, 0], [8, 0]], "anchor_heights": [5, 5, 5],
            "frames": [ [[-8, 6, 7], [0, 6, 7], [8, 6, 7]] ] }
        ],
        "groups": [ { "id": "centre", "mirrors": true, "shapeIds": ["middle"] } ]
      } }]
    }
    """;

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_line_on_the_centre_line_is_lofted_as_one_chain_across_it(bool turn)
    {
        var shape = SketchLayout.Parse(Middle(turn))!.Layers![0].Layout!.Shapes[0]!;
        var fold = new Fold(turn ? FoldMode.Rot180 : FoldMode.MirrorZ);
        var chain = ShapeLoft.Chain(shape, fold);

        await Assert.That(chain.Count).IsEqualTo(3);
        await Assert.That(chain[0].Points.Select(point => point[1]).Distinct().ToList()).IsEquivalentTo(new[] { -6.0 });
        // The image runs the way the centre line does, so no rail crosses another.
        await Assert.That(chain[0].Points[0][0]).IsEqualTo(chain[1].Points[0][0]);

        // One curve through seven, five and seven is level where it crosses the centre line. Two lofts meeting
        // there would each have climbed a course by the second block out.
        var tops = Tops(Middle(turn));
        foreach (var z in new[] { -2, -1, 0, 1 })
            await Assert.That(tops[(0, z)]).IsEqualTo(Floor + 5);
        foreach (var (cell, top) in tops)
            await Assert.That(tops[fold.ImageCell(cell.X, cell.Z, 1)]).IsEqualTo(top);
    }

    [Test]
    [Arguments("""{"id":"s1","type":"rectangle","min_x":0,"max_x":9,"min_z":0,"max_z":9,"frames":[[[1,1,4]]]}""", "is a rectangle")]
    [Arguments("""{"id":"s1","type":"polygon","vertices":[[0,0],[9,0],[9,9]],"frames":[[[1,1,4]]]}""", "no height at each of its own points")]
    [Arguments("""{"id":"s1","type":"polygon","vertices":[[0,0],[9,0],[9,9]],"anchor_heights":[2,2,2],"frames":[[[1,1]]]}""", "not a list of `[x, z, height]`")]
    public async Task Frames_the_build_cannot_read_are_named(string shape, string says)
    {
        var layout = "{\"symmetry\":{\"mode\":\"rot_180\",\"centerX\":0,\"centerZ\":0},"
            + "\"layers\":[{\"base_y\":0,\"layout\":{\"shapes\":[" + shape + "],"
            + "\"groups\":[{\"id\":\"i\",\"name\":\"I\",\"shapeIds\":[\"s1\"]}]}}]}";

        var findings = SketchLayoutCheck.Check(layout);

        await Assert.That(findings.Any(finding => finding.Rule == SketchRules.PerVertexHeightUnread
                                                  && finding.Message.Contains(says, StringComparison.Ordinal))).IsTrue();
    }
}
