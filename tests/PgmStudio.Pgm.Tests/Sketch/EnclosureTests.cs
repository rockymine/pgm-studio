using PgmStudio.Geom;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A polygon stating <c>operation: enclose</c> is the floor of an underground section: the build
/// derives the void, the surround and the roof outward from it, part by part, on the drawn half and on every
/// image.</summary>
public sealed class EnclosureTests
{
    private const int Land = 12;
    private const int LaneTop = 8;
    private const int LandingTop = 6;

    // A lane and a lower landing beside it, one enclosure of two shapes, under land 12 thick, drawn clear of the
    // board's centre. The lane's edge 0 lies along z 60 and carries an entry 5 wide.
    private static string Board(string mode = "rot_180", string lane = "", string? operation = null, string land = "") => $$"""
    {
      "setup": { "mirror_mode": "{{mode}}", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "height": {{Land}},
            "vertices": [[40, 40], [130, 40], [130, 130], [40, 130]] {{land}} },
          { "id": "lane", "type": "polygon", "operation": "{{operation ?? "enclose"}}", "floor": 0, "height": {{LaneTop}},
            "vertices": [[70, 60], [79, 60], [79, 100], [70, 100]],
            "entries": [{ "edge": 0, "width": 5 }] {{lane}} },
          { "id": "landing", "type": "polygon", "operation": "{{operation ?? "enclose"}}", "floor": 0, "height": {{LandingTop}},
            "vertices": [[79, 88], [90, 88], [90, 100], [79, 100]] }
        ],
        "groups": []
      } }]
    }
    """;

    private static Enclosure Drawn(string board) => SketchRasterizer.Enclosures(board)[0];

    private static ILookup<(int X, int Z), ColumnSegment> Columns(string board) =>
        SketchRasterizer.RasterizeColumns(board).ToLookup(run => run.Cell);

    private static int Distance((int X, int Z) cell, IEnumerable<(int X, int Z)> to) =>
        to.Min(other => Math.Max(Math.Abs(other.X - cell.X), Math.Abs(other.Z - cell.Z)));

    [Test]
    public async Task Shapes_whose_floors_touch_are_one_enclosure_under_one_roof()
    {
        var enclosures = SketchRasterizer.Enclosures(Board("none"));

        await Assert.That(enclosures.Count).IsEqualTo(1);
        await Assert.That(enclosures[0].Shapes).IsEquivalentTo(["lane", "landing"]);
        await Assert.That(enclosures[0].Floor[(72, 70)]).IsEqualTo(LaneTop);
        await Assert.That(enclosures[0].Floor[(85, 95)]).IsEqualTo(LandingTop);
    }

    [Test]
    public async Task Every_ring_of_the_surround_is_its_stated_width_from_the_outline()
    {
        var enclosure = Drawn(Board("none"));
        var floor = enclosure.Floor.Keys.ToList();
        var passage = enclosure.Entries.SelectMany(entry => entry.Passage.Keys).ToHashSet();
        var inside = floor.Concat(enclosure.Void).Concat(passage).ToList();

        foreach (var cell in enclosure.Void)
            await Assert.That(Distance(cell, floor)).IsBetween(1, Enclosure.VoidWidth);
        foreach (var cell in enclosure.Fill)
            await Assert.That(Distance(cell, inside)).IsBetween(1, Enclosure.FillWidth);
        foreach (var cell in enclosure.Bedrock)
            await Assert.That(Distance(cell, inside)).IsEqualTo(Enclosure.FillWidth + Enclosure.BedrockWidth);

        // Every cell within the stack's width of the hall is one of its rings: the surround closes round it,
        // and a passage is lined on both sides.
        var hall = floor.Concat(enclosure.Void).ToHashSet();
        var around = hall.SelectMany(cell => Enumerable.Range(-3, 7).SelectMany(dx => Enumerable.Range(-3, 7).Select(dz => (cell.X + dx, cell.Z + dz))))
            .Distinct().Where(cell => !hall.Contains(cell)).ToList();
        foreach (var cell in around)
            await Assert.That(enclosure.Fill.Contains(cell) || enclosure.Bedrock.Contains(cell) || passage.Contains(cell)).IsTrue();
        foreach (var entry in enclosure.Entries)
        {
            var across = (X: Math.Abs(entry.Out.Z), Z: Math.Abs(entry.Out.X));
            foreach (var cell in entry.Passage.Keys.Where(cell => !passage.Contains((cell.X - across.X, cell.Z - across.Z))))
            {
                await Assert.That(enclosure.Fill.Contains((cell.X - across.X, cell.Z - across.Z))).IsTrue();
                await Assert.That(enclosure.Fill.Contains((cell.X - 2 * across.X, cell.Z - 2 * across.Z))).IsTrue();
                var third = (cell.X - 3 * across.X, cell.Z - 3 * across.Z);
                await Assert.That(enclosure.Bedrock.Contains(third) || enclosure.Fill.Contains(third)).IsTrue();
            }
        }
        await Assert.That(enclosure.Fill.Overlaps(enclosure.Bedrock) || enclosure.Void.Overlaps(enclosure.Fill)).IsFalse();
    }

    [Test]
    public async Task No_void_lies_past_an_entrys_face_and_the_surround_ends_three_past_it()
    {
        var enclosure = Drawn(Board("none"));
        var entry = enclosure.Entries.Single();

        await Assert.That(entry.Out).IsEqualTo((0, -1));
        await Assert.That(entry.Face.Select(cell => cell.X).Order()).IsEquivalentTo([72, 73, 74, 75, 76]);
        await Assert.That(entry.Face.All(cell => cell.Z == 60)).IsTrue();
        await Assert.That(enclosure.Void.Any(cell => cell.Z < 60)).IsFalse();
        await Assert.That(enclosure.Fill.Concat(enclosure.Bedrock).Min(cell => cell.Z))
            .IsEqualTo(60 - Enclosure.FillWidth - Enclosure.BedrockWidth);
        await Assert.That(entry.Passage.Count).IsEqualTo(5 * (Enclosure.FillWidth + Enclosure.BedrockWidth));
        await Assert.That(entry.Passage.Values.Distinct()).IsEquivalentTo([LaneTop]);
    }

    [Test]
    [Arguments("", 13)]
    [Arguments(""", "clearance": 15""", 15)]
    public async Task The_roofs_floor_is_the_highest_top_and_the_clearance_over_it(string stated, int clearance)
    {
        var board = Board("none", lane: stated);
        var enclosure = Drawn(board);
        var columns = Columns(board);

        await Assert.That(enclosure.RoofY).IsEqualTo(LaneTop + clearance);
        foreach (var cell in enclosure.Roofed)
        {
            var roof = columns[cell].Single(run => run.Layer == "ground");
            var lipped = enclosure.Entries.Any(entry => entry.Passage.ContainsKey(cell));
            await Assert.That(roof.YFloor).IsEqualTo(lipped ? enclosure.RoofY - Enclosure.LipHeight : enclosure.RoofY);
            await Assert.That(roof.YTop).IsEqualTo(enclosure.RoofY + 1 + Enclosure.CoverDepth);
        }
    }

    [Test]
    public async Task Ground_standing_over_the_roof_stays()
    {
        var board = Board("none", land: """, "anchor_heights": [12, 12, 40, 40]""");
        var enclosure = Drawn(board);
        var open = SketchRasterizer.RasterizeColumns(Board("none", operation: "add", land: """, "anchor_heights": [12, 12, 40, 40]"""))
            .ToDictionary(run => run.Cell, run => run.YTop);
        var columns = Columns(board);

        foreach (var cell in enclosure.Roofed)
            await Assert.That(columns[cell].Max(run => run.YTop)).IsEqualTo(Math.Max(open[cell], enclosure.RoofY + 3));
        await Assert.That(enclosure.Roofed.Any(cell => open[cell] > enclosure.RoofY + 3)).IsTrue();
    }

    [Test]
    public async Task A_column_is_floor_void_fill_or_bedrock_under_the_roof()
    {
        var board = Board("none");
        var enclosure = Drawn(board);
        var columns = Columns(board);

        foreach (var (cell, top) in enclosure.Floor)
        {
            var floor = columns[cell].Single(run => run.Layer == enclosure.MadeLayer);
            await Assert.That((floor.YFloor, floor.YTop)).IsEqualTo((0, top));
        }
        foreach (var cell in enclosure.Void)
            await Assert.That(columns[cell].Select(run => run.Layer)).IsEquivalentTo(["ground"]);
        foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
        {
            var wall = columns[cell].Single(run => run.Layer == enclosure.MadeLayer);
            await Assert.That((wall.YFloor, wall.YTop)).IsEqualTo((0, enclosure.RoofY));
        }
        await Assert.That(SketchRasterizer.MadeLayers(SketchLayout.Stated(board))).Contains(enclosure.MadeLayer);
    }

    [Test]
    public async Task A_lip_hangs_from_the_roof_across_each_entry()
    {
        var board = Board("none", lane: "");
        var lipped = Board("none").Replace("\"width\": 5", "\"width\": 5, \"lip\": 2");
        foreach (var (stated, height) in new[] { (board, 3), (lipped, 2) })
        {
            var enclosure = Drawn(stated);
            var columns = Columns(stated);
            foreach (var (cell, top) in enclosure.Entries.Single().Passage)
            {
                var runs = columns[cell].OrderBy(run => run.YFloor).ToList();
                await Assert.That(runs.Count).IsEqualTo(2);
                await Assert.That(runs[0].YTop).IsEqualTo(top);
                await Assert.That(runs[1].YFloor).IsEqualTo(enclosure.RoofY - height);
            }
        }
    }

    [Test]
    [Arguments("rot_180")]
    [Arguments("rot_90")]
    [Arguments("mirror_x")]
    [Arguments("mirror_z")]
    [Arguments("mirror_d1")]
    [Arguments("mirror_d2")]
    public async Task An_image_holds_the_drawn_enclosures_own_cells(string mode)
    {
        var board = Board(mode);
        var enclosures = SketchRasterizer.Enclosures(board);
        var axes = Symmetry.OrbitAxes(mode);
        var columns = Columns(board);

        await Assert.That(enclosures.Count).IsEqualTo(1 + axes.Length);
        var drawn = enclosures[0];
        for (var at = 0; at < axes.Length; at++)
        {
            var image = enclosures[at + 1];
            (int X, int Z) Carry((int X, int Z) cell) => Symmetry.ApplyCell(cell.X, cell.Z, axes[at], 0, 0);
            await Assert.That(image.Void.SetEquals(drawn.Void.Select(Carry))).IsTrue();
            await Assert.That(image.Fill.SetEquals(drawn.Fill.Select(Carry))).IsTrue();
            await Assert.That(image.Bedrock.SetEquals(drawn.Bedrock.Select(Carry))).IsTrue();
            foreach (var (cell, top) in drawn.Floor) await Assert.That(image.Floor[Carry(cell)]).IsEqualTo(top);
            foreach (var cell in drawn.Roofed)
            {
                var (here, there) = (columns[cell].Select(Span).Order().ToList(), columns[Carry(cell)].Select(Span).Order().ToList());
                await Assert.That(there).IsEquivalentTo(here);
            }
        }

        static (int, int, string) Span(ColumnSegment run) => (run.YFloor, run.YTop, run.Layer);
    }

    [Test]
    public async Task Each_part_is_a_stage_and_the_ground_cut_at_it_is_that_parts_ground()
    {
        var board = Board();
        var history = SketchRasterizer.GroundHistory(board);
        var stages = history.Select(stage => stage.Stage).Where(stage => stage.StartsWith("enclose ", StringComparison.Ordinal)).ToList();

        await Assert.That(stages).IsEquivalentTo(Enclosure.Parts.Select(part => $"enclose lane {part}"));

        // Before the first part the shapes are the add they are laid as, with no run of the enclosure's own.
        var before = SketchRasterizer.RasterizeColumns(SketchSteps.Through(board, "shapes"));
        await Assert.That(before.Select(run => run.Layer).Distinct()).IsEquivalentTo(["ground"]);

        var standing = before.ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
        foreach (var stage in stages)
        {
            var cut = SketchSteps.Through(board, stage);
            await Assert.That(SketchRasterizer.GroundHistory(cut)[^1].Stage).IsEqualTo(stage);

            // The columns that differ from the stage before are the ones the stage's record names.
            var after = SketchRasterizer.RasterizeColumns(cut).ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
            var moved = standing.Select(column => column.Key).Union(after.Select(column => column.Key))
                .Where(cell => !Solid(standing[cell]).SetEquals(Solid(after[cell]))).ToHashSet();
            await Assert.That(moved.SetEquals(history.Single(entry => entry.Stage == stage).Courses.Keys)).IsTrue();
            standing = after;
        }
        var whole = SketchRasterizer.RasterizeColumns(board).ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
        await Assert.That(whole.All(column => Solid(column).SetEquals(Solid(standing[column.Key])))).IsTrue();

        static HashSet<int> Solid(IEnumerable<(int Floor, int Top)> runs) =>
            [.. runs.SelectMany(run => Enumerable.Range(run.Floor, run.Top - run.Floor))];
    }

    [Test]
    public async Task The_record_of_the_stages_leaves_every_replayed_column_where_it_stands()
    {
        var last = SketchRasterizer.GroundStages(Board())[^1];
        var built = SketchRasterizer.Courses(last.Columns!);

        await Assert.That(last.Kind).IsEqualTo(GroundStageKind.Enclosure);
        foreach (var (cell, span) in last.Record!)
            await Assert.That(built[cell].TopCourse).IsEqualTo(span.TopCourse);
    }

    [Test]
    [Arguments(""", "type": "circle" """, "not a polygon")]
    [Arguments(""", "clearance": 9""", "13 or more")]
    [Arguments(""", "cover": 4""", "1 to 2")]
    [Arguments(""", "height_mode": "level" """, "beside")]
    [Arguments(""", "entries": [{ "edge": 7, "width": 5 }]""", "edges 0 to 3")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 12 }]""", "9 blocks long")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "lip": 5 }]""", "2 to 3 high")]
    [Arguments(""", "vertices": [[70, 60], [79, 64], [79, 100], [70, 100]]""", "neither x nor z")]
    public async Task An_enclosure_that_cannot_be_read_is_named_and_laid_as_an_add(string stated, string why)
    {
        // A later key of a JSON object replaces an earlier one, so the statement overrides the lane's own.
        var board = Board("none", lane: stated);
        var findings = SketchLayoutCheck.Check(board);

        var unread = findings.Where(finding => finding.Rule == SketchRules.PerVertexHeightUnread).ToList();
        await Assert.That(unread.Count).IsEqualTo(1);
        await Assert.That(unread[0].Message).Contains(why);
        await Assert.That(unread[0].Subjects).IsEquivalentTo(["lane"]);
        await Assert.That(SketchRasterizer.Enclosures(board).SelectMany(enclosure => enclosure.Shapes)).DoesNotContain("lane");
    }

    [Test]
    public async Task A_readable_enclosure_raises_no_finding()
    {
        await Assert.That(SketchLayoutCheck.Check(Board()).Select(finding => finding.Rule)).IsEmpty();
    }
}
