using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A shape drawn once over the centre stands the same on every image, also where its outline runs through block centres.</summary>
public sealed class ShapeOverTheCentreTests
{
    private const string Diamond = """[[0, -16], [16, 0], [0, 16], [-16, 0]]""";

    // An outline from block centre to block centre: straight edges and corners both lie on centres.
    private const string Slab = """[[-9.5, -4.5], [9.5, -4.5], [9.5, 4.5], [-9.5, 4.5]]""";

    private static string Board(string mode, string outline, string stated = "") => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [ { "id": "middle", "type": "polygon", "operation": "add", "floor": 0, "height": 10, "vertices": {{outline}} {{stated}} } ],
        "groups": [ { "id": "centre", "mirrors": false, "shapeIds": ["middle"] } ]
      } }],
      "fixes": 0
    }
    """;

    private static Dictionary<Column, int> Tops(string board) =>
        SketchRasterizer.RasterizeColumns(board).GroupBy(run => run.Cell).ToDictionary(runs => runs.Key, runs => runs.Max(run => run.YTop));

    private static async Task StandsAlike(string board)
    {
        var tops = Tops(board);
        var fold = SketchLayout.Parse(board).Fold();
        var unlike = tops.Where(column => Enumerable.Range(1, fold.Order - 1).Any(image =>
            tops.GetValueOrDefault(fold.ImageCell(column.Key.X, column.Key.Z, image), -1) != column.Value)).Select(column => column.Key).ToList();

        await Assert.That(tops.Count).IsGreaterThan(0);
        await Assert.That(unlike).IsEmpty();
    }

    [Test]
    [MatrixDataSource]
    public async Task A_diamond_stands_alike_under_every_symmetry(
        [Matrix("rot_180", "rot_90", "mirror_x", "mirror_z", "mirror_d1", "mirror_d2")] string mode) => await StandsAlike(Board(mode, Diamond));

    [Test]
    [Arguments("rot_180")]
    [Arguments("mirror_x")]
    [Arguments("mirror_z")]
    public async Task A_straight_edge_on_block_centres_stands_alike(string mode) => await StandsAlike(Board(mode, Slab));

    [Test]
    [Arguments("rot_180", "6, 12, 6, 12")]
    [Arguments("mirror_d2", "6, 6, 12, 12")]
    public async Task A_shape_with_a_height_at_each_corner_stands_alike(string mode, string heights) =>
        await StandsAlike(Board(mode, Diamond, $", \"anchor_heights\": [{heights}]"));

    [Test]
    public async Task A_shape_that_cuts_cuts_the_same_columns_on_every_image()
    {
        const string ground = """{ "id": "ground", "type": "rectangle", "operation": "add", "floor": 0, "height": 10, "min_x": -30, "max_x": 30, "min_z": -30, "max_z": 30 },""";
        var board = Board("mirror_d2", Diamond).Replace("\"shapes\": [", $"\"shapes\": [ {ground}").Replace("\"polygon\", \"operation\": \"add\"", "\"polygon\", \"operation\": \"subtract\"")
            .Replace("[\"middle\"]", "[\"ground\", \"middle\"]");

        await StandsAlike(board);
        await Assert.That(Tops(board).ContainsKey((15, 0))).IsFalse();
    }

    [Test]
    public async Task No_column_is_lost_and_only_those_on_the_outline_come_in()
    {
        var stood = Shape.Polygon([[0, -16], [16, 0], [0, 16], [-16, 0]]).Cells().ToHashSet();
        var stands = Tops(Board("mirror_d2", Diamond)).Keys.ToHashSet();

        await Assert.That(stood.IsSubsetOf(stands)).IsTrue();
        await Assert.That(stands.Except(stood).All(cell => Math.Abs(cell.X + 0.5) + Math.Abs(cell.Z + 0.5) == 16)).IsTrue();
        await Assert.That(stands.Contains((15, 0))).IsTrue();
    }

    [Test]
    public async Task A_shape_beside_the_centre_keeps_the_columns_it_has()
    {
        const string aside = "[[40, -16], [56, 0], [40, 16], [24, 0]]";

        await Assert.That(Tops(Board("rot_180", aside)).Count).IsEqualTo(Shape.Polygon([[40, -16], [56, 0], [40, 16], [24, 0]]).Cells().Count());
    }
}
