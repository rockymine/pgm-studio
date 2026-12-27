using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>Meshes over an underside and beside each other.</summary>
public sealed class SketchMeshPairTests
{
    // A mesh over x minX to maxX and z 0 to 20, its points every two blocks and three past its rim.
    private static string Mesh(string id, int minX, int maxX, Func<int, int, int> height)
    {
        var points = string.Join(",", from x in Enumerable.Range(0, (maxX - minX + 6) / 2 + 1).Select(i => minX - 3 + i * 2)
                                      from z in Enumerable.Range(0, 14).Select(i => -3 + i * 2)
                                      select $"[{x},{z},{height(x, z)}]");
        return $$"""
            { "id": "{{id}}", "type": "polygon", "operation": "add", "floor": 0,
              "vertices": [[{{minX}}, 0], [{{maxX}}, 0], [{{maxX}}, 20], [{{minX}}, 20]], "points": [{{points}}] }
            """;
    }

    private static List<ColumnSegment> Build(string mode, int baseY, string underside, params string[] shapes) =>
        SketchRasterizer.RasterizeColumns(
            $$$"""
            { "symmetry": { "mode": "{{{mode}}}", "centerX": 0, "centerZ": 0 },
              "layers": [{ "id": "ground", "base_y": {{{baseY}}}, {{{underside}}}
                "layout": { "shapes": [ {{{string.Join(",", shapes)}}} ], "groups": [] } }], "fixes": 0 }
            """);

    [Test]
    public async Task A_leaning_mesh_over_an_underside_is_as_thick_at_its_high_end_as_at_its_low()
    {
        var columns = Build("none", 0, """ "underside": {"edge": 3, "taper": 0.8}, """,
            Mesh("rock", 0, 80, (x, _) => 30 + x / 4));
        int Thick(int x) => columns.Single(column => column.X == x && column.Z == 10) is var at ? at.YTop - at.YFloor : 0;

        await Assert.That(Math.Abs(Thick(72) - Thick(7))).IsLessThanOrEqualTo(2);
    }

    [Test]
    [Arguments("none")]
    [Arguments("rot_180")]
    public async Task Two_meshes_with_a_shared_edge_leave_no_column_lower_than_both_sides(string mode)
    {
        var columns = Build(mode, 0, "",
            Mesh("west", -30, 0, (x, _) => 25 + Math.Abs(x) / 5), Mesh("east", 0, 30, (x, _) => 25 + Math.Abs(x) / 5));
        var tops = columns.ToDictionary(column => (column.X, column.Z), column => column.YTop);

        for (var z = 3; z < 17; z++)
            await Assert.That(Math.Min(tops[(-1, z)], tops[(0, z)])).IsGreaterThanOrEqualTo(24);
    }
}
