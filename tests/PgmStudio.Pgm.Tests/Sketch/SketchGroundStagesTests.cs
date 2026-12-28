using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Solve;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The ground's history names every standing shape as a stage of its own, and the layout stopped after
/// a stage is the ground the history says stood then.</summary>
public sealed class SketchGroundStagesTests
{
    // A plate tilted from 6 in the west to 16 in the east on the drawn half of a half-turn board, and four
    // standing shapes on it in document order: a mesa, a plinth raised over ground the mesa partly covers, and
    // two draped walls, the second crossing the plinth. One modifier states an id, one does not,
    // and both stand clear of the standing shapes.
    private static string Board(bool grouped) => $$"""
    {
      "symmetry": { "mode": "rot_180", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "polygon", "operation": "add",
            "vertices": [[4, -30], [64, -30], [64, 30], [4, 30]], "anchor_heights": [6, 16, 16, 6], "floor": 0 },
          { "id": "mesa", "type": "rectangle", "operation": "add", "height_mode": "level", "skirt": 2,
            "min_x": 10, "min_z": -20, "max_x": 24, "max_z": -6, "height": 22, "floor": 0 },
          { "id": "plinth", "type": "rectangle", "operation": "add", "height_mode": "raise",
            "min_x": 20, "min_z": -10, "max_x": 30, "max_z": 2, "height": 3, "floor": 0 },
          { "id": "wall", "type": "polyline", "operation": "add", "height_mode": "drape", "radius": 2,
            "vertices": [[8, 12], [40, 20]], "height": 2, "floor": 0 },
          { "id": "fence", "type": "polyline", "operation": "add", "height_mode": "drape", "radius": 2,
            "vertices": [[26, -16], [26, 10]], "height": 4, "floor": 0 }
        ],
        "groups": [ {{(grouped ? """{ "id": "half", "mirrors": true, "shapeIds": ["plate", "mesa", "plinth", "wall", "fence"] }""" : "")}} ]
      } }],
      "modifiers": [
        { "id": "hill", "op": "mound", "rise": 5,
          "mask": { "areas": [ { "type": "ellipse", "center_x": 52, "center_z": 18, "radius": 6 } ], "mirror": true } },
        { "op": "mound", "rise": 3,
          "mask": { "areas": [ { "type": "ellipse", "center_x": 52, "center_z": -18, "radius": 5 } ], "mirror": true } }
      ]
    }
    """;

    private static readonly string[] StandingStages = ["shape:mesa", "shape:plinth", "shape:wall", "shape:fence"];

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
    public async Task Every_standing_shape_is_a_stage_between_the_drawn_shapes_and_the_modifiers(bool grouped)
    {
        var stages = SketchRasterizer.GroundHistory(Board(grouped)).Select(made => made.Name).ToList();

        await Assert.That(stages[0]).IsEqualTo("shapes");
        await Assert.That(stages.Skip(1).Take(4).ToList()).IsEquivalentTo(StandingStages);
        await Assert.That(stages.Skip(5).Take(2).All(stage => stage.StartsWith("modifier:", StringComparison.Ordinal))).IsTrue();
        await Assert.That(stages.Skip(7).ToList()).IsEquivalentTo(GroundFixes.Stages);
        await Assert.That(stages.Count).IsEqualTo(7 + GroundFixes.Count);
        await Assert.That(stages.Distinct().Count()).IsEqualTo(7 + GroundFixes.Count);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_ground_after_a_stage_is_the_ground_the_history_says_stood_then(bool grouped)
    {
        var board = Board(grouped);
        var history = SketchRasterizer.GroundHistory(board);

        var stood = UnfixedGround.Tops(StagedGround.After(board, "shapes").Columns);
        var drawn = history[0].Courses;
        await Assert.That(stood.Count).IsEqualTo(drawn.Count);
        await Assert.That(stood.All(column => drawn[column.Key].Highest + 1 == column.Value)).IsTrue();

        foreach (var step in history.Skip(1))
        {
            var stage = step.Name;
            var after = UnfixedGround.Tops(StagedGround.After(board, stage).Columns);
            var moved = after.Where(column => stood[column.Key] != column.Value)
                             .ToDictionary(column => column.Key,
                                           column => (Floor: Math.Min(stood[column.Key], column.Value),
                                                      Top: Math.Max(stood[column.Key], column.Value) - 1));
            await Assert.That(after.Count).IsEqualTo(stood.Count);
            await Assert.That(moved.Count).IsEqualTo(step.Columns.Count()).Because(stage);
            await Assert.That(moved.All(column => step.Courses.GetValueOrDefault(column.Key).Union(step.Removed.GetValueOrDefault(column.Key))
                                         == CourseSet.Span(column.Value.Floor, column.Value.Top)))
                .IsTrue().Because(stage);
            // A fix finds nothing on a board without its artefact; every other stage moves ground.
            if (!stage.StartsWith("fix:", StringComparison.Ordinal)) await Assert.That(moved.Count > 0).IsTrue().Because(stage);
            stood = after;
        }

        var whole = Tops(board);
        await Assert.That(stood.All(column => whole[column.Key] == column.Value)).IsTrue();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_stage_holds_the_same_courses_on_both_halves_of_a_mirrored_board(bool grouped)
    {
        foreach (var move in SketchRasterizer.GroundHistory(Board(grouped)))
        {
            var courses = move.Courses;
            var unmatched = courses.Count(column =>
                !courses.TryGetValue(new Fold(FoldMode.Rot180).ImageCell(column.Key.X, column.Key.Z, 1), out var image)
                || image != column.Value);
            await Assert.That(unmatched).IsEqualTo(0).Because(move.Name);
        }
    }

    [Test]
    public async Task A_standing_shape_cut_away_whole_is_still_a_stage_and_holds_nothing()
    {
        const string board = """
        {
          "symmetry": { "mode": "none", "centerX": 0, "centerZ": 0 },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add", "min_x": 0, "min_z": 0, "max_x": 20, "max_z": 20, "height": 5 },
              { "id": "gone", "type": "rectangle", "operation": "add", "height_mode": "level",
                "min_x": 30, "min_z": 0, "max_x": 36, "max_z": 6, "height": 9 },
              { "id": "cut", "type": "rectangle", "operation": "subtract", "min_x": 28, "min_z": -2, "max_x": 38, "max_z": 8 }
            ], "groups": [] } }]
        }
        """;
        var history = SketchRasterizer.GroundHistory(board);

        await Assert.That(history.Select(made => made.Name).ToList()).IsEquivalentTo([.. new[] { "shapes", "shape:gone" }, .. GroundFixes.Stages]);
        await Assert.That(history[1].Courses.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Two_standing_shapes_stating_one_id_are_two_stages_with_names_of_their_own()
    {
        const string board = """
        {
          "symmetry": { "mode": "none", "centerX": 0, "centerZ": 0 },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add", "min_x": 0, "min_z": 0, "max_x": 20, "max_z": 20, "height": 5 },
              { "id": "post", "type": "rectangle", "operation": "add", "height_mode": "raise",
                "min_x": 2, "min_z": 2, "max_x": 4, "max_z": 4, "height": 3 },
              { "id": "post", "type": "rectangle", "operation": "add", "height_mode": "raise",
                "min_x": 12, "min_z": 12, "max_x": 14, "max_z": 14, "height": 6 }
            ], "groups": [] } }]
        }
        """;
        var history = SketchRasterizer.GroundHistory(board);

        await Assert.That(history.Select(made => made.Name).ToList())
            .IsEquivalentTo([.. new[] { "shapes", "shape:post", "shape:post #2" }, .. GroundFixes.Stages]);
        await Assert.That(history[1].Courses.Keys.All(cell => cell.X < 5)).IsTrue();
        await Assert.That(history[2].Courses.Keys.All(cell => cell.X > 11)).IsTrue();
    }

    [Test]
    public async Task A_stage_the_history_does_not_hold_is_refused()
    {
        await Assert.That(() => StagedGround.After(Board(true), "shape:nowhere")).Throws<ArgumentException>();
    }
}
