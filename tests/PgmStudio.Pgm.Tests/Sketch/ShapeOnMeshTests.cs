using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A shape measured from the ground under it reads the ground a mesh made there, on every image.</summary>
public sealed class ShapeOnMeshTests
{
    private const int Level = 14;

    private const string Patch = """
        { "id": "patch", "type": "rectangle", "operation": "add", "min_x": -5, "min_z": -45, "max_x": 5, "max_z": -35, "height": 1, "height_mode": "drape" }
        """;

    // Land from (-20, -60) to (20, -20) whose points all stand at one height, and the shapes over it.
    private static string Board(string over, string mode = "none", bool grouped = false, double corner = Level) => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "vertices": [[-20, -60], [20, -60], [20, -20], [-20, -20]],
            "points": [[-20, -60, {{Level}}], [20, -60, {{Level}}], [20, -20, {{corner}}], [-20, -20, {{Level}}]] }
          {{(over.Length > 0 ? "," : "")}} {{over}}
        ],
        "groups": [ {{(grouped ? """{ "id": "half", "mirrors": true, "shapeIds": ["land", "patch", "slab"] }""" : "")}} ]
      } }],
      "fixes": 0
    }
    """;

    private static Dictionary<Column, int> Tops(string board) =>
        SketchRasterizer.RasterizeColumns(board).GroupBy(run => run.Cell).ToDictionary(runs => runs.Key, runs => runs.Max(run => run.YTop));

    private static bool OnPatch(Column cell) => cell is { X: >= -5 and < 5, Z: >= -45 and < -35 };

    [Test]
    [Arguments("drape", 1)]
    [Arguments("raise", 3)]
    [Arguments("sink", 3)]
    public async Task It_is_measured_from_the_mesh_and_leaves_the_mesh_round_it(string word, int height)
    {
        var tops = Tops(Board(Patch.Replace("drape", word).Replace("\"height\": 1", $"\"height\": {height}")));
        var expected = word == "sink" ? Level - height : Level + height;

        await Assert.That(tops.Where(column => OnPatch(column.Key)).All(column => column.Value == expected)).IsTrue();
        await Assert.That(tops.Where(column => !OnPatch(column.Key)).All(column => column.Value == Level)).IsTrue();
    }

    [Test]
    public async Task A_drape_follows_a_sloped_mesh_column_by_column()
    {
        var bare = Tops(Board("", corner: 30));
        var draped = Tops(Board(Patch, corner: 30));

        await Assert.That(bare.Values.Distinct().Count()).IsGreaterThan(4);
        foreach (var (cell, top) in bare) await Assert.That(draped[cell]).IsEqualTo(OnPatch(cell) ? top + 1 : top);
    }

    [Test]
    [Arguments("rot_180", true)]
    [Arguments("rot_180", false)]
    [Arguments("mirror_z", true)]
    [Arguments("mirror_z", false)]
    public async Task It_stands_alike_on_the_image(string mode, bool grouped)
    {
        var board = Board(Patch, mode, grouped, corner: 30);
        var tops = Tops(board);
        var fold = SketchLayout.Parse(board).Fold();

        await Assert.That(tops.All(column => tops[fold.ImageCell(column.Key.X, column.Key.Z, 1)] == column.Value)).IsTrue();
        await Assert.That(tops[(0, -40)]).IsEqualTo(Tops(Board("", corner: 30))[(0, -40)] + 1);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task One_drawn_over_the_image_of_a_mesh_stands_as_one_drawn_over_the_mesh(bool grouped)
    {
        var across = Patch.Replace("\"min_z\": -45", "\"min_z\": 35").Replace("\"max_z\": -35", "\"max_z\": 45");

        await Assert.That(Tops(Board(across, "rot_180", grouped, corner: 30))).IsEquivalentTo(Tops(Board(Patch, "rot_180", grouped, corner: 30)));
    }

    [Test]
    public async Task A_level_shape_stated_after_it_keeps_its_own_height()
    {
        const string slab = """{ "id": "slab", "type": "rectangle", "operation": "add", "min_x": -2, "min_z": -42, "max_x": 2, "max_z": -38, "height": 20, "height_mode": "level" }""";
        var tops = Tops(Board($"{Patch}, {slab}"));

        await Assert.That(tops[(0, -40)]).IsEqualTo(20);
    }

    [Test]
    public async Task The_history_names_it_after_the_mesh()
    {
        var stages = SketchRasterizer.GroundHistory(Board(Patch)).Select(stage => stage.Name).ToList();

        await Assert.That(stages.IndexOf("shape:patch")).IsGreaterThan(stages.IndexOf("shape:land"));
    }

    [Test]
    public async Task Stopping_the_ground_after_the_mesh_leaves_the_mesh_bare()
    {
        var stopped = Tops(SketchSteps.Through(Board(Patch), "shape:land"));

        await Assert.That(stopped.Values.All(top => top == Level)).IsTrue();
    }
}
