using PgmStudio.Build.Lay;
using PgmStudio.Criteria;
using PgmStudio.Build;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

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
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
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

    private static ILookup<Column, ColumnSegment> Columns(string board) =>
        SketchRasterizer.RasterizeColumns(board).ToLookup(run => run.Cell);

    private static int Distance(Column cell, IEnumerable<Column> to) =>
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
            await Assert.That(Distance(cell, floor)).IsBetween(1, EnclosureLimits.Void.Lowest);
        foreach (var cell in enclosure.Fill)
            await Assert.That(Distance(cell, inside)).IsBetween(1, EnclosureLimits.Fill.Lowest);
        foreach (var cell in enclosure.Bedrock)
            await Assert.That(Distance(cell, inside)).IsEqualTo(EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest);

        // Every cell within the stack's width of the hall is one of its rings: the surround closes round it,
        // and a passage is lined on both sides.
        var hall = floor.Concat(enclosure.Void).ToHashSet();
        var around = hall.SelectMany(cell => Enumerable.Range(-3, 7).SelectMany(dx => Enumerable.Range(-3, 7).Select(dz => (cell.X + dx, cell.Z + dz))))
            .Distinct().Where(cell => !hall.Contains(cell)).ToList();
        foreach (var cell in around)
            await Assert.That(enclosure.Fill.Contains(cell) || enclosure.Bedrock.Contains(cell) || passage.Contains(cell)).IsTrue();
        foreach (var entry in enclosure.Entries)
        {
            var (outX, outZ) = entry.Frame.Turn.Direction(0, 1);
            var across = (X: Math.Abs(outZ), Z: Math.Abs(outX));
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

        await Assert.That(entry.Frame.Turn.Direction(0, 1)).IsEqualTo((0, -1));
        await Assert.That(entry.Face.Select(cell => cell.X).Order()).IsEquivalentTo([72, 73, 74, 75, 76]);
        await Assert.That(entry.Face.All(cell => cell.Z == 60)).IsTrue();
        await Assert.That(enclosure.Void.Any(cell => cell.Z < 60)).IsFalse();
        await Assert.That(enclosure.Fill.Concat(enclosure.Bedrock).Min(cell => cell.Z))
            .IsEqualTo(60 - EnclosureLimits.Fill.Lowest - EnclosureLimits.Bedrock.Lowest);
        await Assert.That(entry.Passage.Count).IsEqualTo(5 * (EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest));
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
            await Assert.That(roof.YFloor).IsEqualTo(lipped ? enclosure.RoofY - EnclosureLimits.Lip.Highest : enclosure.RoofY);
            await Assert.That(roof.YTop).IsEqualTo(enclosure.RoofY + 1 + EnclosureLimits.Cover.Highest);
        }
    }

    [Test]
    [Arguments("none")]
    [Arguments("rot_180")]
    [Arguments("rot_90")]
    [Arguments("mirror_x")]
    public async Task A_shape_stating_a_clearance_under_13_stands_under_a_lower_roof_of_its_own(string mode)
    {
        const int lower = 5;
        var board = Board(mode, lane: $$""", "clearance": {{lower}}""");
        var enclosures = SketchRasterizer.Enclosures(board);
        var drawn = enclosures[0];
        var columns = Columns(board);
        var slabs = drawn.BedrockRuns(columns.SelectMany(runs => runs)).Where(run => run.YTop == run.YFloor + 1)
            .ToDictionary(run => run.Cell, run => run.YFloor);
        var lane = drawn.Floor.Keys.Where(cell => cell.X < 79).ToList();
        var passage = drawn.Entries.Single().Passage.Keys.ToHashSet();

        await Assert.That(drawn.RoofY).IsEqualTo(LandingTop + EnclosureLimits.Clearance.Lowest);
        await Assert.That(drawn.Entries.Single().LipFloorY).IsEqualTo(LaneTop + lower - EnclosureLimits.Lip.Highest);
        foreach (var cell in drawn.Floor.Keys)
        {
            var roof = lane.Contains(cell) ? LaneTop + lower : drawn.RoofY;
            var stands = Math.Max(Land, roof + 1 + EnclosureLimits.Cover.Highest);
            var over = columns[cell].Where(run => run.Layer == "ground").ToList();
            await Assert.That(drawn.RoofYAt(cell)).IsEqualTo(roof);
            await Assert.That(slabs[cell]).IsEqualTo(roof);
            if (roof < drawn.RoofY)
            {
                var face = columns[cell].Single(run => run.Layer == drawn.LowerRoofLayer);
                await Assert.That((face.YFloor, face.YTop)).IsEqualTo((roof, Math.Min(stands, drawn.RoofY)))
                    .Because("the column over a lower roof is the enclosure's up to the hall's roof");
                await Assert.That(over.Select(run => (run.YFloor, run.YTop)))
                    .IsEquivalentTo(stands > drawn.RoofY ? [(drawn.RoofY, stands)] : Array.Empty<Column>());
            }
            else await Assert.That(over.Select(run => (run.YFloor, run.YTop))).IsEquivalentTo([(roof, stands)]);
            await Assert.That(columns[cell].Single(run => run.Layer == drawn.PartsLayer).YTop).IsEqualTo(drawn.Floor[cell]);
        }
        foreach (var cell in drawn.Roofed.Where(cell => !drawn.Floor.ContainsKey(cell) && !passage.Contains(cell)))
            await Assert.That(drawn.RoofYAt(cell)).IsEqualTo(drawn.RoofY);

        var axes = FoldModes.Asked(mode).Turns();
        for (var at = 0; at < axes.Count; at++)
            foreach (var cell in lane)
                await Assert.That(enclosures[at + 1].RoofYAt(axes[at].CellAbout(cell.X, cell.Z, 0, 0))).IsEqualTo(LaneTop + lower);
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

    // A mesh over the whole board with a peak over the lane, with the lane stated or not.
    private static string Meshed(bool lane) => $$"""
    {
      "symmetry": { "mode": "none", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0,
            "vertices": [[40, 40], [130, 40], [130, 130], [40, 130]], "points": [[74.5, 80.5, 45], [100.5, 100.5, 14]] }
          {{(lane ? """
          , { "id": "lane", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8,
            "vertices": [[70, 60], [79, 60], [79, 100], [70, 100]] }
          """ : "")}}
        ],
        "groups": []
      } }]
    }
    """;

    [Test]
    public async Task A_mesh_over_the_floor_is_the_land_over_the_roof()
    {
        var board = Meshed(lane: true);
        var enclosure = Drawn(board);
        var open = SketchRasterizer.RasterizeColumns(Meshed(lane: false)).ToDictionary(run => run.Cell, run => run.YTop);
        var columns = Columns(board);

        foreach (var cell in enclosure.Floor.Keys)
            await Assert.That(columns[cell].Max(run => run.YTop)).IsEqualTo(Math.Max(open[cell], enclosure.RoofY + 3));
        await Assert.That(enclosure.Floor.Keys.Any(cell => open[cell] > enclosure.RoofY + 3)).IsTrue();
    }

    [Test]
    public async Task A_column_is_floor_void_fill_or_bedrock_under_the_roof()
    {
        var board = Board("none");
        var enclosure = Drawn(board);
        var columns = Columns(board);

        foreach (var (cell, top) in enclosure.Floor)
        {
            var floor = columns[cell].Single(run => run.Layer == enclosure.PartsLayer);
            await Assert.That((floor.YFloor, floor.YTop)).IsEqualTo((0, top));
        }
        foreach (var cell in enclosure.Void)
            await Assert.That(columns[cell].Select(run => run.Layer)).IsEquivalentTo(["ground"]);
        foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
        {
            var wall = columns[cell].Single(run => run.Layer == enclosure.PartsLayer);
            await Assert.That((wall.YFloor, wall.YTop)).IsEqualTo((0, enclosure.RoofY));
        }
        await Assert.That(SketchRasterizer.PieceLayers(SketchImages.Stated(board))).Contains(enclosure.PartsLayer);
        var piece = SketchRasterizer.DrawnPieces(board).Single(piece => piece.Id == enclosure.Id);
        await Assert.That(piece.Kind).IsEqualTo(PieceKinds.Enclosure);
        await Assert.That(piece.Layers).IsEquivalentTo([enclosure.PartsLayer, enclosure.LowerRoofLayer]);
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
        var board = Board(mode, lane: Stated);
        var enclosures = SketchRasterizer.Enclosures(board);
        var axes = FoldModes.Asked(mode).Turns();
        var columns = Columns(board);

        await Assert.That(enclosures.Count).IsEqualTo(1 + axes.Count);
        var drawn = enclosures[0];
        for (var at = 0; at < axes.Count; at++)
        {
            var image = enclosures[at + 1];
            Column Carry(Column cell) => axes[at].CellAbout(cell.X, cell.Z, 0, 0);
            await Assert.That(image.Void.SetEquals(drawn.Void.Select(Carry))).IsTrue();
            await Assert.That(image.Fill.SetEquals(drawn.Fill.Select(Carry))).IsTrue();
            await Assert.That(image.Bedrock.SetEquals(drawn.Bedrock.Select(Carry))).IsTrue();
            await Assert.That(image.Open.SetEquals(drawn.Open.Select(Carry))).IsTrue();
            await Assert.That(image.Entries.Single().Lip.SetEquals(drawn.Entries.Single().Lip.Select(Carry))).IsTrue();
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
    [Arguments(0, "floor void surround roof")]
    [Arguments(1, "plates floor void surround roof flights")]
    [Arguments(4, "treads plates floor void surround roof flights cheeks")]
    public async Task Each_part_is_a_stage_and_the_ground_after_it_is_that_parts_ground(int rise, string parts)
    {
        var board = rise == 0 ? Board() : Flighted(rise, "rot_180");
        var history = SketchRasterizer.GroundHistory(board);
        var stages = history.Where(stage => Enclosure.Parts.Contains(stage.Part)).Select(stage => stage.Name).ToList();

        await Assert.That(stages).IsEquivalentTo(parts.Split(' ').Select(part => $"shape:lane {part}"));

        // Before the first part the shapes are the add they are laid as, with no run of the enclosure's own.
        var before = StagedGround.After(board, "shapes").Columns;
        await Assert.That(before.Select(run => run.Layer).Distinct()).IsEquivalentTo(["ground"]);

        var standing = before.ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
        foreach (var stage in stages)
        {
            // The columns that differ from the stage before are the ones the stage's record names.
            var after = StagedGround.After(board, stage).Columns.ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
            var moved = standing.Select(column => column.Key).Union(after.Select(column => column.Key))
                .Where(cell => !Solid(standing[cell]).SetEquals(Solid(after[cell]))).ToHashSet();
            var step = history.Single(entry => entry.Name == stage);
            await Assert.That(moved.SetEquals(step.Columns)).IsTrue();
            await Assert.That(moved.All(cell => Solid(after[cell]).Except(Solid(standing[cell])).ToHashSet()
                .SetEquals(step.Courses.GetValueOrDefault(cell).Courses()))).IsTrue();
            await Assert.That(moved.All(cell => Solid(standing[cell]).Except(Solid(after[cell])).ToHashSet()
                .SetEquals(step.Removed.GetValueOrDefault(cell).Courses()))).IsTrue();
            standing = after;
        }
        var whole = SketchRasterizer.RasterizeColumns(board).ToLookup(run => run.Cell, run => (run.YFloor, run.YTop));
        await Assert.That(whole.All(column => Solid(column).SetEquals(Solid(standing[column.Key])))).IsTrue();

        static HashSet<int> Solid(IEnumerable<(int Floor, int Top)> runs) =>
            [.. runs.SelectMany(run => Enumerable.Range(run.Floor, run.Top - run.Floor))];
    }

    [Test]
    [Arguments("shape:lane floor")]
    [Arguments("shape:lane roof")]
    public async Task The_ground_under_an_enclosure_is_on_its_layer_from_its_floor_on(string stage)
    {
        var floor = SketchRasterizer.RasterizeColumns(Board()).Where(run => run.Layer.StartsWith("enclosure ", StringComparison.Ordinal))
            .Select(run => run.Cell).ToHashSet();
        var layers = StagedGround.After(Board(), stage).Columns.ToLookup(run => run.Cell, run => run.Layer);

        await Assert.That(floor).IsNotEmpty();
        await Assert.That(floor.Where(cell => layers.Contains(cell) && !layers[cell].Any(layer => layer.StartsWith("enclosure ", StringComparison.Ordinal)))).IsEmpty();
    }

    [Test]
    public async Task The_record_of_the_stages_leaves_every_replayed_column_where_it_stands()
    {
        var last = SketchRasterizer.GroundStages(Board())[^1];
        var built = SketchRasterizer.Courses(last.Columns!);

        await Assert.That(last.Step.Kind).IsEqualTo(GroundKinds.Enclosure);
        foreach (var (cell, span) in last.Record!)
            await Assert.That(built[cell].Highest).IsEqualTo(span.Highest);
    }

    [Test]
    [Arguments(""", "type":"ellipse" """, "not a polygon")]
    [Arguments(""", "clearance": 2""", "clearance of 2 blocks, less than 3 blocks")]
    [Arguments(""", "cover": 4""", "cover of 4 blocks, more than 2 blocks")]
    [Arguments(""", "height_mode": "level" """, "beside")]
    [Arguments(""", "entries": [{ "edge": 7, "width": 5 }]""", "edges 0 to 3")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 12 }]""", "9 blocks long")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "lip": 5 }]""", "lip of 5 blocks, more than 3 blocks")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 8 }]""", "8 blocks, more than 7 blocks")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 0 }]""", "0 blocks, less than 1 block")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": -8 }]""", "8 blocks, more than 7 blocks")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 4, "place": 9 }]""", "9 blocks, less than 10 blocks")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "place": 12 }]""", "only a flight has a flat entry plate")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 4, "cheeks": "sloped" }]""", "cheek form 'sloped'")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 1, "cheeks": "level" }]""", "no flight climbing more than a block")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": -4, "cheeks": "none" }]""", "no flight climbing more than a block")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 4, "cheek_height": 2 }]""", "no `cheeks: level`")]
    [Arguments(""", "entries": [{ "edge": 0, "width": 5, "rise": 4, "cheeks": "level", "cheek_height": 0 }]""", "cheek height of 0 blocks, less than 1 block")]
    [Arguments(""", "vertices": [[70, 60], [79, 64], [79, 100], [70, 100]]""", "neither x nor z")]
    [Arguments(""", "added_void": [[[82, 70], [88, 70]]]""", "`added_void` (1) with fewer than 3 points")]
    [Arguments(""", "openings": [[[60, 70], [67], [67, 75]]]""", "`openings` (1) with a point that is not [x, z]")]
    [Arguments(""", "cores": [[[60, 78], [60.2, 78], [60.2, 78.2]]]""", "`cores` (1) that covers no block")]
    [Arguments(""", "no_void": [null]""", "`no_void` (1) with fewer than 3 points")]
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
        await Assert.That(SketchLayoutCheck.Check(Board(lane: Stated)).Select(finding => finding.Rule)).IsEmpty();
    }

    // The board with the lane's entry stating a flight. The face lies along z 60 and the flight runs toward z 40.
    private static string Flighted(int rise, string mode = "none", string land = "", string lane = "") =>
        Board(mode, lane: lane).Replace("\"width\": 5", $"\"width\": 5, \"rise\": {rise}").Replace("[[40, 40], [130, 40]", land.Length > 0 ? land : "[[40, 40], [130, 40]");

    [Test]
    [Arguments(1)]
    [Arguments(4)]
    [Arguments(7)]
    [Arguments(-3)]
    [Arguments(-7)]
    public async Task A_flight_bridges_its_rise_in_treads_two_long_from_a_cell_level_with_the_floor(int rise)
    {
        var entry = Drawn(Flighted(rise)).Entries.Single();
        var length = Math.Max(2 * Math.Abs(rise), 3);

        await Assert.That(entry.Flight.Count).IsEqualTo(5 * length);
        foreach (var from in entry.Face)
        {
            var tops = Enumerable.Range(1, length).Select(past => entry.Flight[(from.X, from.Z - past)]).ToList();
            await Assert.That(tops[0]).IsEqualTo(LaneTop);
            await Assert.That(tops[^1]).IsEqualTo(LaneTop + rise);
            for (var past = 1; past < tops.Count; past++)
                await Assert.That(Math.Abs(tops[past] - tops[past - 1])).IsLessThanOrEqualTo(1);
            // No height is held for more than a tread's length before the flight's outer end.
            foreach (var level in tops.Where(top => top != LaneTop + rise).GroupBy(top => top))
                await Assert.That(level.Count()).IsLessThanOrEqualTo(level.Key == LaneTop ? 1 : EnclosureLimits.Tread.Lowest);
            foreach (var past in Enumerable.Range(length + 1, EnclosureLimits.Plate.Lowest))
                await Assert.That(entry.Place[(from.X, from.Z - past)]).IsEqualTo(LaneTop + rise);
        }
    }

    [Test]
    [Arguments(null, 10)]
    [Arguments(10, 10)]
    [Arguments(16, 16)]
    public async Task The_flat_place_is_as_long_as_the_entry_states_and_never_under_ten(int? stated, int expected)
    {
        var board = Flighted(4).Replace("\"rise\": 4", stated is { } place ? $"\"rise\": 4, \"place\": {place}" : "\"rise\": 4");
        var entry = Drawn(board).Entries.Single();

        await Assert.That(entry.Place.Count).IsEqualTo(5 * expected);
        await Assert.That(entry.Place.Values.Distinct()).IsEquivalentTo([LaneTop + 4]);
    }

    [Test]
    public async Task A_tread_past_the_roof_is_open_to_the_sky_and_one_under_it_keeps_the_lip()
    {
        var board = Flighted(4);
        var enclosure = Drawn(board);
        var entry = enclosure.Entries.Single();
        var columns = Columns(board);

        foreach (var (cell, top) in entry.Flight)
        {
            var runs = columns[cell].OrderBy(run => run.YFloor).ToList();
            await Assert.That(runs[0].YTop).IsEqualTo(top);
            if (entry.Passage.ContainsKey(cell))
            {
                await Assert.That(runs.Count).IsEqualTo(2);
                await Assert.That(runs[1].YFloor).IsEqualTo(entry.LipFloorY);
            }
            else
            {
                await Assert.That(runs.Count).IsEqualTo(1);
                await Assert.That(runs[0].Layer).IsEqualTo(enclosure.PartsLayer).Because("a tread past the surround is the enclosure's");
            }
        }
        foreach (var (cell, top) in entry.Place)
            await Assert.That(columns[cell].Single().YTop).IsEqualTo(top);
    }

    [Test]
    public async Task A_cheek_wall_stands_three_wide_beside_a_climbing_flight_and_falls_a_block_a_row_to_its_last_tread()
    {
        var board = Flighted(4);
        var enclosure = Drawn(board);
        var entry = enclosure.Entries.Single();
        var columns = Columns(board);
        var (west, east) = (entry.Face.Min(cell => cell.X), entry.Face.Max(cell => cell.X));

        await Assert.That(entry.Cheeks.Keys.Select(cell => cell.X).Distinct().Order())
            .IsEquivalentTo(Enumerable.Range(west - 3, 3).Concat(Enumerable.Range(east + 1, 3)));
        await Assert.That(entry.Cheeks.Keys.Any(enclosure.Roofed.Contains)).IsFalse();
        foreach (var row in entry.Cheeks.GroupBy(cheek => cheek.Key.X))
        {
            // From the surround outward the top falls a block a row, from a block over the roof's cover down to
            // the last tread's height.
            var tops = row.OrderByDescending(cheek => cheek.Key.Z).Select(cheek => cheek.Value).ToList();
            await Assert.That(tops[0]).IsEqualTo(enclosure.RoofY + 1 + enclosure.Cover);
            await Assert.That(tops[^1]).IsEqualTo(LaneTop + 4);
            for (var at = 1; at < tops.Count; at++) await Assert.That(tops[at]).IsEqualTo(tops[at - 1] - 1);
        }
        foreach (var (cell, top) in entry.Cheeks)
        {
            await Assert.That(columns[cell].Single().YTop).IsEqualTo(top);
            var beside = (Math.Clamp(cell.X, west, east), cell.Z);
            await Assert.That(top).IsGreaterThanOrEqualTo(entry.Flight.TryGetValue(beside, out var tread) ? tread : entry.Place[beside]);
        }

        await Assert.That(Drawn(Flighted(-4)).Entries.Single().Cheeks.Count).IsEqualTo(0);
        await Assert.That(Drawn(Flighted(1)).Entries.Single().Cheeks.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_flat_place_cut_into_a_shapes_ground_names_the_shape_and_the_blocks_it_removes()
    {
        await Assert.That(SketchLayoutCheck.Check(Flighted(4)).Select(finding => finding.Rule)).DoesNotContain(SketchRules.PlaceCutsShape);

        // A wall 20 high across z 44..47 stands in the flat entry plate, which lies at z 51..42 at the last tread's top.
        var walled = Flighted(4).Replace("\"shapes\": [", """
            "shapes": [
              { "id": "wall", "type": "polygon", "operation": "add", "floor": 0, "height": 20,
                "vertices": [[60, 44], [90, 44], [90, 48], [60, 48]] },
            """);
        var cuts = SketchLayoutCheck.Check(walled).Where(finding => finding.Rule == SketchRules.PlaceCutsShape).ToList();
        var place = Drawn(walled).Entries.Single().Place;
        var columns = Columns(walled);
        var removed = columns[(65, 45)].Max(run => run.YTop) - columns[(72, 44)].Max(run => run.YTop);

        await Assert.That(cuts.Count).IsEqualTo(1);
        await Assert.That(cuts[0].Subjects).IsEquivalentTo(["lane", "wall"]);
        await Assert.That(cuts[0].Message).Contains($"removes {removed} blocks at (72, 44)");
        await Assert.That(cuts[0].Message).Contains($"cuts {place.Keys.Count(cell => cell.Z is >= 44 and <= 47)} columns");
    }

    [Test]
    [Arguments(2)]
    [Arguments(4)]
    [Arguments(7)]
    public async Task An_angled_cheek_starts_on_the_higher_of_the_cover_and_the_line_up_from_the_last_tread(int rise)
    {
        var enclosure = Drawn(Flighted(rise, lane: ", \"clearance\": 4"));
        var entry = enclosure.Entries.Single();
        var wall = EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest;
        var head = LaneTop + rise - 1;
        var over = enclosure.RoofYAt(entry.Face[0]) + 1 + enclosure.Cover;
        var anchor = Math.Max(over + wall, head + 2 * rise);

        foreach (var (cell, top) in entry.Cheeks)
        {
            var past = Math.Abs(cell.Z - entry.Face[0].Z);
            await Assert.That(top).IsEqualTo(anchor - past + 1);
        }
        await Assert.That(entry.Cheeks.Values.Min()).IsEqualTo(head + 1);
    }

    [Test]
    public async Task A_level_cheek_stands_over_the_cover_or_its_height_over_the_last_tread_to_the_flight_s_end_and_none_stands_no_wall()
    {
        var level = Drawn(Flighted(4).Replace("\"rise\": 4", "\"rise\": 4, \"cheeks\": \"level\""));
        var entry = level.Entries.Single();
        await Assert.That(entry.Cheeks.Values.Distinct()).IsEquivalentTo([level.RoofYAt(entry.Face[0]) + 1 + level.Cover]);
        await Assert.That(entry.Cheeks.Keys.All(cell => Math.Abs(cell.Z - entry.Face[0].Z) <= 8)).IsTrue();
        await Assert.That(entry.Cheeks.Keys.Any(cell => Math.Abs(cell.Z - entry.Face[0].Z) == 8)).IsTrue();

        var lower = Drawn(Flighted(4).Replace("\"rise\": 4", "\"rise\": 4, \"cheeks\": \"level\", \"cheek_height\": 2")).Entries.Single();
        await Assert.That(lower.Cheeks.Values.Distinct()).IsEquivalentTo([LaneTop + 4 - 1 + 2 + 1]);

        var none = Drawn(Flighted(4).Replace("\"rise\": 4", "\"rise\": 4, \"cheeks\": \"none\""));
        await Assert.That(none.Entries.Single().Cheeks.Count).IsEqualTo(0);
        await Assert.That(none.Laid).DoesNotContain(StampParts.Cheeks);
    }

    [Test]
    public async Task An_image_carries_the_treads_the_flat_place_and_the_cheeks()
    {
        var copies = SketchRasterizer.Enclosures(Flighted(4, "rot_180"));
        var (drawn, image) = (copies[0].Entries.Single(), copies[1].Entries.Single());

        foreach (var (part, carried) in new[] { (drawn.Flight, image.Flight), (drawn.Place, image.Place), (drawn.Cheeks, image.Cheeks) })
        {
            await Assert.That(carried.Count).IsEqualTo(part.Count);
            foreach (var (cell, top) in part)
                await Assert.That(carried[new Fold(FoldMode.Rot180).ImageCell(cell.X, cell.Z, 1)]).IsEqualTo(top);
        }
    }

    // What the lane states beside its floor. Void is added east of the lane's void (x 82..87, z 70..79) and past
    // its entry beside the passage (x 77..80, z 46..59); it is held back east of the lane (x 79..81, z 62..66);
    // two openings run west through the surround (x 60..66, z 70..74 and z 82..86), with a core between them
    // (x 60..63, z 78).
    private const string Stated = """
        , "added_void": [[[82, 70], [88, 70], [88, 80], [82, 80]], [[77, 46], [81, 46], [81, 60], [77, 60]]],
          "no_void": [[[79, 62], [82, 62], [82, 67], [79, 67]]],
          "openings": [[[60, 70], [67, 70], [67, 75], [60, 75]], [[60, 82], [67, 82], [67, 87], [60, 87]]],
          "cores": [[[60, 78], [64, 78], [64, 79], [60, 79]]]
        """;

    private static IEnumerable<Column> Block(int minX, int maxX, int minZ, int maxZ) =>
        Enumerable.Range(minX, maxX - minX + 1).SelectMany(x => Enumerable.Range(minZ, maxZ - minZ + 1).Select(z => new Column(x, z)));

    // A square enclosure with a hole 12 across cut by a subtract that follows it, as a composed donut is drawn.
    private static string Holed(string hall = "") => $$"""
    {
      "symmetry": { "mode": "none", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "hall", "type": "polygon", "operation": "enclose", "floor": 0, "height": {{LaneTop}},
            "vertices": [[60, 60], [96, 60], [96, 96], [60, 96]], "entries": [{ "edge": 0, "width": 8 }] {{hall}} },
          { "id": "hole", "type": "polygon", "operation": "subtract", "floor": 0, "height": {{LaneTop}},
            "vertices": [[72, 72], [84, 72], [84, 84], [72, 84]] }
        ],
        "groups": []
      } }]
    }
    """;

    [Test]
    public async Task A_hole_a_subtract_cuts_in_the_floor_holds_the_surround()
    {
        var enclosure = Drawn(Holed());
        var floor = enclosure.Floor.Keys.ToList();

        foreach (var cell in Block(72, 83, 72, 83))
        {
            var distance = Distance(cell, floor);
            await Assert.That(enclosure.Floor.ContainsKey(cell)).IsFalse();
            await Assert.That(enclosure.Void.Contains(cell)).IsEqualTo(distance <= EnclosureLimits.Void.Lowest);
            await Assert.That(enclosure.Fill.Contains(cell))
                .IsEqualTo(distance > EnclosureLimits.Void.Lowest && distance <= EnclosureLimits.Void.Lowest + EnclosureLimits.Fill.Lowest);
            await Assert.That(enclosure.Bedrock.Contains(cell))
                .IsEqualTo(distance == EnclosureLimits.Void.Lowest + EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest);
        }
    }

    [Test]
    public async Task An_added_void_over_a_hole_makes_it_void_under_the_roof()
    {
        var board = Holed(""", "added_void": [[[72, 72], [84, 72], [84, 84], [72, 84]]]""");
        var enclosure = Drawn(board);
        var columns = Columns(board);

        foreach (var cell in Block(72, 83, 72, 83))
        {
            await Assert.That(enclosure.Void.Contains(cell)).IsTrue();
            await Assert.That(enclosure.Open.Contains(cell)).IsFalse();
            await Assert.That(columns[cell].Select(run => (run.Layer, run.YFloor))).IsEquivalentTo([("ground", enclosure.RoofY)]);
        }
    }

    [Test]
    public async Task An_added_void_is_void_from_the_bottom_to_the_roof_and_the_surround_is_grown_round_it()
    {
        var board = Board("none", lane: Stated);
        var enclosure = Drawn(board);
        var columns = Columns(board);
        var added = Block(82, 87, 70, 79).ToList();
        var inside = enclosure.Floor.Keys.Concat(enclosure.Void).Concat(enclosure.Entries.SelectMany(entry => entry.Passage.Keys)).ToList();

        foreach (var cell in added)
        {
            await Assert.That(enclosure.Void.Contains(cell)).IsTrue();
            await Assert.That(columns[cell].Select(run => (run.Layer, run.YFloor))).IsEquivalentTo([("ground", enclosure.RoofY)]);
        }
        foreach (var cell in Block(79, 93, 67, 82).Where(cell => !inside.Contains(cell)))
        {
            var distance = Distance(cell, inside);
            await Assert.That(enclosure.Fill.Contains(cell)).IsEqualTo(distance <= EnclosureLimits.Fill.Lowest);
            await Assert.That(enclosure.Bedrock.Contains(cell)).IsEqualTo(distance == EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest);
        }
    }

    [Test]
    public async Task A_held_back_region_carries_no_void_and_the_surround_stands_there()
    {
        var enclosure = Drawn(Board("none", lane: Stated));

        foreach (var cell in Block(79, 81, 62, 66))
        {
            await Assert.That(enclosure.Void.Contains(cell)).IsFalse();
            await Assert.That(enclosure.Fill.Contains(cell) || enclosure.Bedrock.Contains(cell)).IsTrue();
        }
        await Assert.That(Drawn(Board("none")).Void.Contains((80, 64))).IsTrue();
    }

    [Test]
    public async Task An_opening_is_void_under_the_roof_through_the_surround_and_open_at_its_outer_end()
    {
        var board = Board("none", lane: Stated);
        var enclosure = Drawn(board);
        var columns = Columns(board);
        var roofed = enclosure.Roofed.ToHashSet();
        var surround = enclosure.Fill.Concat(enclosure.Bedrock).ToHashSet();

        foreach (var cell in Block(60, 66, 70, 74).Concat(Block(60, 66, 82, 86)))
        {
            await Assert.That(enclosure.Void.Contains(cell)).IsTrue();
            await Assert.That(surround.Contains(cell)).IsFalse();
            await Assert.That(roofed.Contains(cell)).IsTrue();
            await Assert.That(columns[cell].Select(run => (run.Layer, run.YFloor))).IsEquivalentTo([("ground", enclosure.RoofY)]);
        }
        // Its sides are lined as the floor is, and nothing of the surround lies past its outer end at x 60.
        foreach (var x in Enumerable.Range(60, 4))
        {
            await Assert.That(enclosure.Fill.Contains((x, 68)) && enclosure.Fill.Contains((x, 69))).IsTrue();
            await Assert.That(enclosure.Bedrock.Contains((x, 67))).IsTrue();
        }
        await Assert.That(surround.Any(cell => cell.X < 60)).IsFalse();
    }

    [Test]
    public async Task A_pillars_core_is_bedrock_from_the_bottom_to_the_roof()
    {
        var board = Board("none", lane: Stated);
        var enclosure = Drawn(board);
        var columns = Columns(board);
        var runs = enclosure.BedrockRuns(SketchRasterizer.RasterizeColumns(board)).Select(run => (run.Cell, run.YFloor, run.YTop)).ToHashSet();

        foreach (var cell in Block(60, 63, 78, 78))
        {
            await Assert.That(enclosure.Bedrock.Contains(cell)).IsTrue();
            await Assert.That(enclosure.Fill.Contains(cell)).IsFalse();
            var wall = columns[cell].Single(run => run.Layer == enclosure.PartsLayer);
            await Assert.That((wall.YFloor, wall.YTop)).IsEqualTo((0, enclosure.RoofY));
            await Assert.That(runs).Contains((cell, 0, enclosure.RoofY));
        }
        await Assert.That(Drawn(Board("none")).Bedrock.Contains((60, 78))).IsFalse();
    }

    [Test]
    public async Task Void_added_past_an_entry_is_open_to_the_sky_under_a_lip_from_wall_to_wall_and_beside_a_cheek()
    {
        var board = Flighted(4, lane: Stated);
        var enclosure = Drawn(board);
        var entry = enclosure.Entries.Single();
        var columns = Columns(board);
        var roofed = enclosure.Roofed.ToHashSet();

        // In the passage's rows, z 57..59, the void beside the passage is roofed and the lip hangs over it.
        await Assert.That(entry.Lip.SetEquals(Block(72, 80, 57, 59))).IsTrue();
        foreach (var cell in Block(77, 80, 57, 59))
            await Assert.That(columns[cell].Select(run => (run.Layer, run.YFloor))).IsEquivalentTo([("ground", entry.LipFloorY)]);

        // Past the surround the void is open from the bottom to the sky, and no surround stands beside it.
        await Assert.That(enclosure.Open.SetEquals(Block(77, 80, 46, 56))).IsTrue();
        foreach (var cell in enclosure.Open)
        {
            await Assert.That(roofed.Contains(cell)).IsFalse();
            await Assert.That(columns[cell].Any()).IsFalse();
        }
        await Assert.That(enclosure.Fill.Concat(enclosure.Bedrock).Any(cell => cell.Z < 57 && cell.X is >= 69 and <= 83)).IsFalse();

        // The cheek on the void's side stands on its far edge, x 81..83, and beside the flat entry plate past the void,
        // x 77..79; the other beside the treads and the place.
        await Assert.That(entry.Cheeks.Keys.Where(cell => cell.Z >= 46).Select(cell => cell.X).Distinct().Order()).IsEquivalentTo([69, 70, 71, 81, 82, 83]);
        await Assert.That(entry.Cheeks.Keys.Where(cell => cell.Z < 46).Select(cell => cell.X).Distinct().Order()).IsEquivalentTo([69, 70, 71, 77, 78, 79]);
    }
}
