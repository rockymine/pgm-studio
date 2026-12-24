using PgmStudio.Build;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// S2e: SketchRasterizer turns a stored sketch layout into the finished world's solid (x,z) cells —
/// the 4-step add/subtract/override set algebra, ring rasterization (rect/circle/polygon), and
/// per-island mirror copies. Cell output is asserted directly (no DB / island detection).
/// </summary>
public sealed class SketchRasterizerTests
{
    private static HashSet<Column> Raster(string json) => SketchRasterizer.Rasterize(json).ToHashSet();

    [Test]
    public async Task Add_rectangle_rasterizes_to_block_cells()
    {
        // mirror centre far away + mirrors:false → no mirror copy, just the primary rect.
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","override":false,"min_x":0,"max_x":4,"min_z":0,"max_z":4}],
                   "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Count).IsEqualTo(16);            // 4×4
        await Assert.That(cells.Contains((0, 0))).IsTrue();
        await Assert.That(cells.Contains((3, 3))).IsTrue();
        await Assert.That(cells.Contains((4, 4))).IsFalse();
    }

    [Test]
    [Arguments("[]")]
    [Arguments("""[{"id":"i1","name":"A","mirrors":true,"shapeIds":["a","h"]}]""")]
    public async Task A_hole_across_the_seam_is_a_hole_in_both_halves(string groups)
    {
        // The island reaches ten blocks over the seam at x = 0 and the hole six, so each half covers what the other cuts.
        var cells = Raster($$"""
        {"symmetry":{"mode":"mirror_x","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","override":false,"min_x":-10,"max_x":30,"min_z":0,"max_z":20},
            {"id":"h","type":"rectangle","operation":"subtract","override":false,"min_x":-6,"max_x":8,"min_z":5,"max_z":15}],
            "groups":{{groups}} } }]}
        """);
        await Assert.That(cells.Where(cell => cell.Z is >= 5 and < 15 && cell.X is >= -8 and < 8)).IsEmpty();
        await Assert.That(cells.Count).IsEqualTo(60 * 20 - 16 * 10);
    }

    [Test]
    public async Task A_round_ended_path_covers_past_its_ends_where_a_square_one_stops()
    {
        static string Path(string ends) => $$$"""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"polyline","operation":"add","override":false,
                   "vertices":[[0.5,0.5],[10.5,0.5]],"radius":2{{{ends}}}}],
                   "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a"]}]} }]}
        """;
        var square = Raster(Path(""));
        var round = Raster(Path(",\"stroke_ends\":\"round\""));

        await Assert.That(square.Contains((-2, 0))).IsFalse();
        await Assert.That(round.Contains((-2, 0))).IsTrue();
        await Assert.That(round.Contains((12, 0))).IsTrue();
        await Assert.That(round.IsSupersetOf(square)).IsTrue();
    }

    /// <summary><b>Two masses meeting at one height keep the deeper column.</b> A deck drawn over the ground
    /// it crosses tops out where that ground does, and which of the two the cell takes its floor from decided
    /// whether the column reached bedrock or hung over void. Read off the list order it was not the same
    /// answer on the two halves of a mirrored board — the primary half compares two authored shapes, the
    /// mirrored half compares an image against what is already there — so a seam came out solid on one face
    /// and a deck over void on the other. The merge reads the floor, which makes it commutative.</summary>
    [Test]
    public async Task A_deck_and_the_ground_it_crosses_at_one_height_mirror_alike()
    {
        // Lindenkreuz's seam in miniature: an island drawn on the -z half from bedrock to y20, and a viaduct
        // deck spanning the middle at the same top over a floor of 16. Where they overlap the column is the
        // island's — and the same on the image, which is the whole point.
        var columns = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"island","type":"rectangle","operation":"add","min_x":-6,"max_x":6,"min_z":-6,"max_z":-1,
            "floor":0,"height":20},
           {"id":"deck","type":"rectangle","operation":"add","min_x":-2,"max_x":2,"min_z":-2,"max_z":2,
            "floor":16,"height":4}],
          "groups":[{"id":"g","name":"G","mirrors":true,"shapeIds":["island","deck"]}]}}]}
        """);

        var floorAt = new Dictionary<Column, int>();
        foreach (var segment in columns)
            floorAt[(segment.X, segment.Z)] = Math.Min(floorAt.GetValueOrDefault((segment.X, segment.Z), int.MaxValue),
                                                       segment.YFloor);

        // The seam row the island and the deck share, and its rot_180 image.
        foreach (var x in (int[])[-2, -1, 0, 1, 2])
        {
            await Assert.That(floorAt[(x, -2)]).IsEqualTo(0).Because($"the island reaches bedrock at ({x}, -2)");
            await Assert.That(floorAt[(-1 - x, 1)]).IsEqualTo(0).Because($"and at its image ({-1 - x}, 1)");
        }

        // Away from the island the deck is still a deck: a floor of 16 over void.
        await Assert.That(floorAt[(0, 0)]).IsEqualTo(16);
    }

    [Test]
    public async Task An_override_add_standing_in_ground_keeps_the_ground_under_its_floor()
    {
        // A mass from y0 to y10 and a wall over part of it whose floor is y4: the wall's columns run from the
        // ground's own floor, not from y4 over a shaft. Where the same wall stands over nothing — a deck past
        // the ground's edge — its stated floor is kept, because the gap under a deck is drawn on purpose.
        var columns = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"mass","type":"rectangle","operation":"add","override":false,"min_x":0,"max_x":10,"min_z":0,"max_z":10,"floor":0,"height":10},
            {"id":"wall","type":"rectangle","operation":"add","override":true,"min_x":8,"max_x":14,"min_z":0,"max_z":2,"floor":4,"height":8},
            {"id":"deck","type":"rectangle","operation":"add","override":true,"min_x":2,"max_x":4,"min_z":4,"max_z":6,"floor":14,"height":2}],
          "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["mass","wall","deck"]}]} }]}
        """);
        var inGround = columns.Single(c => c is { X: 9, Z: 1 });
        await Assert.That(inGround.YFloor).IsEqualTo(0);
        await Assert.That(inGround.YTop).IsEqualTo(12);
        var pastTheEdge = columns.Single(c => c is { X: 12, Z: 1 });
        await Assert.That(pastTheEdge.YFloor).IsEqualTo(4);
        var overTheTop = columns.Single(c => c is { X: 3, Z: 5 });
        await Assert.That(overTheTop.YFloor).IsEqualTo(14);
    }

    [Test]
    public async Task Subtract_carves_an_interior_hole()
    {
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","override":false,"min_x":0,"max_x":10,"min_z":0,"max_z":10},
            {"id":"b","type":"rectangle","operation":"subtract","override":false,"min_x":3,"max_x":7,"min_z":3,"max_z":7}],
          "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a","b"]}]} }]}
        """);
        await Assert.That(cells.Count).IsEqualTo(84);            // 100 − 16
        await Assert.That(cells.Contains((0, 0))).IsTrue();
        await Assert.That(cells.Contains((9, 9))).IsTrue();
        await Assert.That(cells.Contains((4, 4))).IsFalse();     // inside the subtract
    }

    [Test]
    public async Task Mirror_x_adds_a_reflected_copy()
    {
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_x","centerX":0,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","override":false,"min_x":20,"max_x":24,"min_z":0,"max_z":4}],
                   "groups":[{"id":"i1","name":"A","mirrors":true,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Count).IsEqualTo(32);            // 16 primary + 16 mirrored
        await Assert.That(cells.Contains((20, 0))).IsTrue();     // primary
        await Assert.That(cells.Contains((-24, 0))).IsTrue();    // mirror across x=0
    }

    [Test]
    public async Task Mirror_d1_adds_a_diagonally_reflected_copy()
    {
        // mirror_d1 across (0,0) maps (x,z) → (z,x): the rect at x∈[20,24],z∈[0,4] reflects to x∈[0,4],z∈[20,24].
        // Guards against the diagonal axes silently falling through to an identity transform.
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_d1","centerX":0,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","override":false,"min_x":20,"max_x":24,"min_z":0,"max_z":4}],
                   "groups":[{"id":"i1","name":"A","mirrors":true,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Count).IsEqualTo(32);            // 16 primary + 16 reflected (disjoint)
        await Assert.That(cells.Contains((20, 0))).IsTrue();     // primary
        await Assert.That(cells.Contains((0, 20))).IsTrue();     // mirror_d1 of (20,0)
    }

    [Test]
    public async Task Circle_rasterizes_a_disc()
    {
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"circle","operation":"add","override":false,"center_x":0,"center_z":0,"radius":5}],
                   "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Contains((0, 0))).IsTrue();      // centre
        await Assert.That(cells.Contains((4, 0))).IsTrue();      // dist 4.5 < 5
        await Assert.That(cells.Contains((5, 5))).IsFalse();     // dist ≈ 7.8 > 5
        await Assert.That(cells.Count is > 60 and < 90).IsTrue(); // ≈ π·25
    }

    [Test]
    public async Task Polygon_rasterizes_its_interior()
    {
        var cells = Raster("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"polygon","operation":"add","override":false,"vertices":[[0,0],[10,0],[0,10]]}],
                   "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Contains((1, 1))).IsTrue();      // inside (x+z < 10)
        await Assert.That(cells.Contains((8, 8))).IsFalse();     // outside the hypotenuse
    }

    [Test]
    public async Task Empty_layout_yields_no_cells()
    {
        await Assert.That(SketchRasterizer.Rasterize("{}").Count).IsEqualTo(0);
        await Assert.That(SketchRasterizer.Rasterize("""{"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[]} }]}""").Count).IsEqualTo(0);
    }

    // ── height ────────────────────────────────────────────────────────────

    [Test]
    public async Task Height_and_floor_give_a_uniform_column()
    {
        // Floor = elevation, Height = thickness: floor 3 + height 12 → the column spans [3, 15].
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4,"height":12,"floor":3}],
                   "groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Count).IsEqualTo(16);
        await Assert.That(cells.All(c => c.YTop == 15 && c.YFloor == 3)).IsTrue();
    }

    [Test]
    public async Task Unset_height_defaults_to_one()
    {
        // A shape with no height is one block tall (top 1, floor 0) — never zero-height.
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4}],
                   "groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.All(c => c.YTop == 1 && c.YFloor == 0)).IsTrue();
    }

    [Test]
    public async Task Negative_floor_and_height_clamp_to_the_minimums()
    {
        // Legacy/out-of-range stored values are clamped on finish: floor >= 0, top >= 1.
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4,"height":-5,"floor":-2}],
                   "groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.All(c => c.YTop == 1 && c.YFloor == 0)).IsTrue();
    }

    [Test]
    public async Task Anchor_heights_ramp_north_to_south()
    {
        // A 10×10 polygon: north edge (z=0) at 0, south edge (z=10) at 20 → YTop rises with z.
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"polygon","operation":"add",
            "vertices":[[0,0],[10,0],[10,10],[0,10]],"anchor_heights":[0,0,20,20]}],
                   "groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        int Top(int x, int z) => cells.First(c => c.X == x && c.Z == z).YTop;
        await Assert.That(Top(5, 0)).IsLessThan(Top(5, 9));      // rises toward the south edge
        await Assert.That(Top(5, 0)).IsEqualTo(1);               // z=0 row centre (z+0.5=0.5 → ~1)
    }

    [Test]
    public async Task Anchor_heights_are_thickness_lifted_by_the_floor()
    {
        // Same ramp but elevated: floor 10 lifts every column, so YFloor is 10 and each top is
        // 10 + the per-vertex thickness (thickness = anchor_heights, not an absolute top).
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"polygon","operation":"add",
            "vertices":[[0,0],[10,0],[10,10],[0,10]],"anchor_heights":[4,4,20,20],"floor":10}],
                   "groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """);
        var south = cells.First(c => c.X == 5 && c.Z == 9);
        await Assert.That(south.YFloor).IsEqualTo(10);            // floor lifts the base
        await Assert.That(south.YTop).IsEqualTo(10 + 19);         // 10 + interpolated thickness at z=9.5
    }

    [Test]
    public async Task Stacked_layers_keep_separate_columns_offset_by_base_y()
    {
        // Two layers over the same footprint: ground (base 0, height 5) + a sky bridge (base 20, height 4).
        // The shared column carries both segments — [0,5] and [20,24] — not one merged span.
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers":[
           {"base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4,"height":5}],"groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]}},
           {"base_y":20,"layout":{"shapes":[{"id":"b","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4,"height":4}],"groups":[{"id":"i2","mirrors":false,"shapeIds":["b"]}]}}
         ]}
        """);
        var col = cells.Where(c => c.X == 1 && c.Z == 1).OrderBy(c => c.YFloor).ToList();
        await Assert.That(col.Count).IsEqualTo(2);
        await Assert.That(col[0]).IsEqualTo(new ColumnSegment(1, 1, 0, 5, "layer0"));
        await Assert.That(col[1]).IsEqualTo(new ColumnSegment(1, 1, 20, 24, "layer1"));
    }

    [Test]
    public async Task A_flat_board_rasterizes_from_its_one_ground_layer()
    {
        // A board with nothing stacked on it is a stack of one, and the mirror fans it the same way.
        var cells = SketchRasterizer.Rasterize("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4}],"groups":[{"id":"i1","mirrors":false,"shapeIds":["a"]}]} }]}
        """).ToHashSet();
        await Assert.That(cells.Count).IsEqualTo(16);
    }

    [Test]
    public async Task Mirror_copy_keeps_the_column_height()
    {
        // rot_180 of a height-12 rect about the origin: both the primary and its mirror are at YTop 12.
        var cells = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":4,"max_x":8,"min_z":4,"max_z":8,"height":12}],
                   "groups":[{"id":"i1","mirrors":true,"shapeIds":["a"]}]} }]}
        """);
        await Assert.That(cells.Any(c => c.X >= 4 && c.YTop == 12)).IsTrue();   // primary
        await Assert.That(cells.Any(c => c.X < 0  && c.YTop == 12)).IsTrue();   // mirror, same height
    }

    [Test]
    public async Task A_hill_reaching_a_structural_room_leaves_its_ground_flat()
    {
        // A room's floor is one course over its whole frame and the bedrock under it is filled column by
        // column, so ground that slopes under a room is a floor spanning air. The room is held, and a Hill
        // whose mask reaches it must therefore leave it alone — while the ground either side of it still
        // takes the lift, which is what makes the Hill worth having.
        const string board = """
        {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{
           "shapes":[
             {"id":"s0","type":"polygon","operation":"add","height":14,
              "vertices":[[-20,0],[20,0],[20,60],[-20,60]]},
             {"id":"room","type":"rectangle","operation":"add","role":"woolRoom","intentRef":"red:blue",
              "height":18,"min_x":-5,"min_z":40,"max_x":5,"max_z":50}],
           "groups":[{"id":"team","mirrors":false,"shapeIds":["s0"]}]}}],
         "modifiers":[{"id":"rise","op":"mound","rise":6,"mask":{"mirror":false,
           "areas":[{"kind":"polygon","points":[[-18,20],[18,20],[18,60],[-18,60]]}]}}]}
        """;

        var top = SketchRasterizer.RasterizeColumns(board).ToDictionary(c => (c.X, c.Z), c => c.YTop);
        var room = Enumerable.Range(-5, 10).SelectMany(x => Enumerable.Range(40, 10).Select(z => (x, z)))
                             .Select(cell => top.GetValueOrDefault(cell, int.MinValue)).ToList();

        await Assert.That(room.Distinct().Count()).IsEqualTo(1);        // the room is one height, everywhere
        await Assert.That(room[0]).IsGreaterThan(int.MinValue);
        // the push still did its job on the ground it was drawn over
        await Assert.That(top[(0, 30)]).IsGreaterThan(14);
    }

    [Test]
    public async Task A_shape_that_marks_itself_kept_clear_reports_its_own_columns()
    {
        // A wall drawn as terrain is terrain: nothing about its material or its layer separates it from the
        // ground beside it, so the shape has to say so itself. What comes back is the marked shape's own
        // footprint, and only that — the ground round it is still ground to dress.
        var kept = SketchRasterizer.KeepClearCells(SketchLayout.Parse("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":10,"min_z":0,"max_z":10},
            {"id":"w","type":"rectangle","operation":"add","override":true,"keepClear":true,
             "min_x":2,"max_x":4,"min_z":0,"max_z":10}],
          "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a","w"]}]} }]}
        """));

        await Assert.That(kept.Count).IsEqualTo(20);             // 2 wide x 10 long
        await Assert.That(kept.Contains((2, 5))).IsTrue();
        await Assert.That(kept.Contains((3, 0))).IsTrue();
        await Assert.That(kept.Contains((1, 5))).IsFalse();      // the ground beside it is not kept
        await Assert.That(kept.Contains((4, 5))).IsFalse();      // max is exclusive, as everywhere else
    }

    [Test]
    public async Task A_marked_shape_keeps_its_mirror_images_clear_too()
    {
        // A prop is fanned through the symmetry frame, so a keep-out that held on one half only would decline
        // one image of a pair and place the other.
        var kept = SketchRasterizer.KeepClearCells(SketchLayout.Parse("""
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"w","type":"rectangle","operation":"add","keepClear":true,
             "min_x":4,"max_x":6,"min_z":4,"max_z":6}],
          "groups":[{"id":"i1","name":"A","mirrors":true,"shapeIds":["w"]}]} }]}
        """));

        await Assert.That(kept.Contains((4, 4))).IsTrue();
        await Assert.That(kept.Contains((-5, -5))).IsTrue();     // its rot_180 image
    }

    [Test]
    public async Task An_unmarked_layout_keeps_nothing_clear()
    {
        var kept = SketchRasterizer.KeepClearCells(SketchLayout.Parse("""
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":0,"max_x":10,"min_z":0,"max_z":10}],
          "groups":[{"id":"i1","name":"A","mirrors":false,"shapeIds":["a"]}]} }]}
        """));
        await Assert.That(kept).IsEmpty();
    }

    // ── a thing: a layer that is not a storey ──────────────────────────────────────────────────────

    /// <summary>A hillside under a thing that seats on it: ground rising a course every two blocks, and
    /// a 6x6 slab drawn at an absolute floor well above it.</summary>
    private const string SeatOnGround = ",\"seat\":\"ground\"";

    private static string Hillside(string seat) =>
        """
        {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"things":[{"id":"thing","kind":"object"}],
         "layers":[
           {"id":"ground","base_y":0,"layout":{"shapes":[
              {"id":"g0","type":"rectangle","operation":"add","min_x":0,"max_x":12,"min_z":0,"max_z":12,"floor":0,"height":9},
              {"id":"g1","type":"rectangle","operation":"add","min_x":6,"max_x":12,"min_z":0,"max_z":12,"floor":0,"height":13}],
            "groups":[{"id":"land","mirrors":false,"shapeIds":["g0","g1"]}]}},
           {"id":"thing","thing":"thing"SEAT,"base_y":0,"layout":{"shapes":[
              {"id":"t0","type":"rectangle","operation":"add","min_x":3,"max_x":9,"min_z":3,"max_z":9,"floor":40,"height":4}],
            "groups":[{"id":"body","mirrors":false,"shapeIds":["t0"]}]}}]}
        """.Replace("SEAT", seat);

    [Test]
    public async Task A_layer_that_states_no_seat_stands_at_the_height_it_was_drawn()
    {
        var spans = SketchRasterizer.RasterizeColumns(Hillside(seat: ""));
        var piece = spans.Where(span => span.Layer == "thing").ToList();
        await Assert.That(piece.Min(span => span.YFloor)).IsEqualTo(40);
    }

    /// <summary>
    /// <b>A thing seats on the lowest column of its own footprint, one course down.</b> The slab covers
    /// ground at 9 and ground at 13; seating on the higher of the two would leave its low side on stilts, so
    /// the low one is what it takes — and the bank standing over that seat is cleared from the footprint
    /// while the ground outside keeps its height.
    /// </summary>
    [Test]
    public async Task A_seated_thing_settles_on_the_low_side_and_the_bank_is_cut_out_of_its_footprint()
    {
        var spans = SketchRasterizer.RasterizeColumns(Hillside(seat: SeatOnGround));
        var piece = spans.Where(span => span.Layer == "thing").ToList();
        await Assert.That(piece.Min(span => span.YFloor)).IsEqualTo(8);      // ground tops at 9, one course down
        await Assert.That(piece.Min(span => span.YTop)).IsEqualTo(12);       // its own four courses came with it

        // Inside the footprint the high ground is cut back to the seat; outside it keeps its own top.
        var inside = spans.Single(span => span.Layer == "ground" && span.Cell == (7, 5));
        var outside = spans.Single(span => span.Layer == "ground" && span.Cell == (11, 5));
        await Assert.That(inside.YTop).IsEqualTo(8);
        await Assert.That(outside.YTop).IsEqualTo(13);
    }

    /// <summary>Every layer of one thing moves together. Two layers naming the same <c>thing</c> seat over
    /// the union of what they cover, so a sculpture whose runs are split across layers stays one shape — the
    /// failure a per-layer seat would produce is the thing coming apart in the air.</summary>
    [Test]
    public async Task Layers_of_one_thing_seat_together()
    {
        const string json = """
        {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"things":[{"id":"thing","kind":"object"}],
         "layers":[
           {"id":"ground","base_y":0,"layout":{"shapes":[
              {"id":"g0","type":"rectangle","operation":"add","min_x":0,"max_x":12,"min_z":0,"max_z":12,"floor":0,"height":9}],
            "groups":[{"id":"land","mirrors":false,"shapeIds":["g0"]}]}},
           {"id":"a","thing":"thing","seat":"ground","base_y":0,"layout":{"shapes":[
              {"id":"a0","type":"rectangle","operation":"add","min_x":3,"max_x":6,"min_z":3,"max_z":6,"floor":40,"height":2}],
            "groups":[{"id":"ab","mirrors":false,"shapeIds":["a0"]}]}},
           {"id":"b","thing":"thing","seat":"ground","base_y":0,"layout":{"shapes":[
              {"id":"b0","type":"rectangle","operation":"add","min_x":3,"max_x":6,"min_z":3,"max_z":6,"floor":50,"height":2}],
            "groups":[{"id":"bb","mirrors":false,"shapeIds":["b0"]}]}}]}
        """;
        var spans = SketchRasterizer.RasterizeColumns(json);
        var lower = spans.Where(span => span.Layer == "a").Select(span => span.YFloor).Distinct().ToList();
        var upper = spans.Where(span => span.Layer == "b").Select(span => span.YFloor).Distinct().ToList();
        await Assert.That(lower).IsEquivalentTo(new[] { 8 });         // the whole thing came down 32
        await Assert.That(upper).IsEquivalentTo(new[] { 18 });        // and the ten blocks between them held
    }

    /// <summary>A ground at 9 rising to 13 from x 6, a wall at 24 with a hole in it, and a second layer over both.</summary>
    private static string WallAnd(string second) =>
        """
        {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"things":[{"id":"keep","kind":"object"},{"id":"deck","kind":"object"}],
         "layers":[
           {"id":"ground","base_y":0,"layout":{"shapes":[
              {"id":"g0","type":"rectangle","operation":"add","min_x":0,"max_x":20,"min_z":0,"max_z":12,"floor":0,"height":9},
              {"id":"g1","type":"rectangle","operation":"add","min_x":6,"max_x":20,"min_z":0,"max_z":12,"floor":0,"height":13}],
            "groups":[{"id":"land","mirrors":false,"shapeIds":["g0","g1"]}]}},
           {"id":"wall","thing":"keep","seat":"ground","base_y":0,"layout":{"shapes":[
              {"id":"w0","type":"rectangle","operation":"add","min_x":3,"max_x":9,"min_z":3,"max_z":9,"floor":24,"height":4}],
            "groups":[{"id":"w","mirrors":false,"shapeIds":["w0"]}]}},
           SECOND]}
        """.Replace("SECOND", second);

    private static string Second(string piece, int minX, int maxX, int floor, int height) =>
        $$$"""
        {"id":"second","thing":"{{{piece}}}","base_y":0,"layout":{"shapes":[
           {"id":"s0","type":"rectangle","operation":"add","min_x":{{{minX}}},"max_x":{{{maxX}}},"min_z":3,"max_z":9,"floor":{{{floor}}},"height":{{{height}}}}],
         "groups":[{"id":"s","mirrors":false,"shapeIds":["s0"]}]}}
        """;

    /// <summary>A layer that states no seat comes down with the seated layer of its piece, whole, whether it is
    /// drawn over that layer or digs in deeper beside it.</summary>
    [Test]
    [Arguments(3, 9, 28, 1)]
    [Arguments(7, 13, 19, 12)]
    public async Task A_seat_on_one_layer_moves_every_layer_of_the_piece(int minX, int maxX, int floor, int height)
    {
        var spans = SketchRasterizer.RasterizeColumns(WallAnd(Second("keep", minX, maxX, floor, height)));
        var wall = spans.Where(span => span.Layer == "wall").Select(span => span.YFloor).Distinct().ToList();
        var second = spans.Where(span => span.Layer == "second").ToList();

        await Assert.That(wall).IsEquivalentTo(new[] { 8 });
        await Assert.That(second.Count).IsEqualTo((maxX - minX) * 6);
        await Assert.That(second.Select(span => (span.YFloor, span.YTop)).Distinct()).IsEquivalentTo(new[] { (floor - 16, floor - 16 + height) });
    }

    /// <summary>Under a layer that digs deeper than the seat the ground is cut to that layer, and to the seat everywhere else.</summary>
    [Test]
    public async Task The_ground_under_each_column_is_cut_to_what_stands_in_it()
    {
        var spans = SketchRasterizer.RasterizeColumns(WallAnd(Second("keep", 7, 13, 19, 12)));
        int Ground(int x) => spans.Single(span => span.Layer == "ground" && span.Cell == (x, 5)).YTop;

        await Assert.That(Ground(6)).IsEqualTo(8);
        await Assert.That(Ground(8)).IsEqualTo(3);
        await Assert.That(Ground(12)).IsEqualTo(3);
        await Assert.That(Ground(14)).IsEqualTo(13);
    }

    /// <summary>A seat cuts ground only: a tower of another piece over the seated wall keeps every block.</summary>
    [Test]
    public async Task A_seat_cuts_no_block_of_another_piece()
    {
        var spans = SketchRasterizer.RasterizeColumns(WallAnd(Second("deck", 7, 13, 11, 12)));
        var tower = spans.Where(span => span.Layer == "second").ToList();

        await Assert.That(tower.Count).IsEqualTo(36);
        await Assert.That(tower.Select(span => (span.YFloor, span.YTop)).Distinct()).IsEquivalentTo(new[] { (11, 23) });
    }

    /// <summary>The same two slabs driven into one another, once as storeys and once as a thing. A
    /// storey losing the gap under it is what <c>SK10</c> is for; a sculpture sinking into the hill it stands
    /// on has no gap to lose, and <c>SK11</c>'s reading of its overhangs — standable ground nothing reaches —
    /// is true of every dome on columns and a fault in none of them.</summary>
    [Test]
    public async Task The_storey_rules_read_a_ground_layer_and_skip_a_thing()
    {
        // A slab drawn INSIDE the ground's own span, and a second one hanging over it with nothing beneath.
        string Board(string piece) =>
            """
            {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"things":[{"id":"thing","kind":"object"}],
             "layers":[
               {"id":"ground","base_y":0,"layout":{"shapes":[
                  {"id":"g0","type":"rectangle","operation":"add","min_x":0,"max_x":20,"min_z":0,"max_z":20,"floor":0,"height":9}],
                "groups":[{"id":"land","mirrors":false,"shapeIds":["g0"]}]}},
               {"id":"foot",THING"base_y":0,"layout":{"shapes":[
                  {"id":"t0","type":"rectangle","operation":"add","min_x":4,"max_x":10,"min_z":4,"max_z":10,"floor":4,"height":4}],
                "groups":[{"id":"a","mirrors":false,"shapeIds":["t0"]}]}},
               {"id":"canopy",THING"base_y":0,"layout":{"shapes":[
                  {"id":"t1","type":"rectangle","operation":"add","min_x":2,"max_x":12,"min_z":2,"max_z":12,"floor":30,"height":2}],
                "groups":[{"id":"b","mirrors":false,"shapeIds":["t1"]}]}}]}
            """.Replace("THING", piece);

        var storeys = SketchLayout.Parse(Board(""));
        var made = SketchLayout.Parse(Board("\"thing\":\"thing\","));

        await Assert.That(SketchLayoutCheck.OverlappingLayerSpans(storeys).Count).IsGreaterThan(0);
        await Assert.That(SketchLayoutCheck.OverlappingLayerSpans(made)).IsEmpty();

        await Assert.That(SketchLayoutCheck.DetachedMasses(storeys).Count).IsGreaterThan(0);
        await Assert.That(SketchLayoutCheck.DetachedMasses(made)).IsEmpty();
    }

    /// <summary>A shape held against the modifier stack keeps its own top on <b>both</b> sides of a mirrored
    /// board. The stack leaves the columns of the shape and of its image alone, so a made terrace keeps its top
    /// at both ends of the board while the meadow beside it takes the stack.</summary>
    [Test]
    public async Task A_held_shape_keeps_its_own_top_on_both_sides_of_a_mirror()
    {
        var columns = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"meadow","type":"rectangle","operation":"add","min_x":-20,"max_x":20,"min_z":10,"max_z":30,
             "floor":0,"height":12},
            {"id":"terrace","type":"rectangle","operation":"add","min_x":-20,"max_x":20,"min_z":30,"max_z":50,
             "floor":0,"height":18,"relief_scope":"hold"}],
          "groups":[{"id":"team","name":"Team","mirrors":true,"shapeIds":["meadow","terrace"]}]}}],
         "modifiers":[{"id":"flat","op":"level","top":15,"mask":{"areas":[{"kind":"board"}],"mirror":true}}]}
        """);

        int Top(int x, int z) => columns.Single(column => column.X == x && column.Z == z).YTop;

        // The terrace's front row and the row of meadow before it, and their rot_180 images: a cell covers
        // [x, x+1), so the image of cell x is -1-x.
        foreach (var x in new[] { -12, 0, 7 })
        {
            await Assert.That((x, Top(x, 30))).IsEqualTo((x, Top(-1 - x, -31)));
            await Assert.That((x, Top(x, 29))).IsEqualTo((x, Top(-1 - x, -30)));
            await Assert.That(Top(x, 30)).IsGreaterThan(Top(x, 29));
            await Assert.That(Top(-1 - x, -31)).IsGreaterThan(Top(-1 - x, -30));
        }
    }

    /// <summary>A mirrored Hill under <c>rot_90</c> hands the same lift to all four of its orbit images.</summary>
    [Test]
    public async Task A_quarter_turn_orbit_carries_the_stack_onto_all_four_images()
    {
        var columns = SketchRasterizer.RasterizeColumns("""
        {"symmetry":{"mode":"rot_90","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"q","type":"rectangle","operation":"add","min_x":-40,"max_x":-10,"min_z":-40,"max_z":-10,"floor":0,"height":4}],
          "groups":[{"id":"team","name":"Team","mirrors":true,"shapeIds":["q"]}]}}],
         "modifiers":[{"id":"knoll","op":"mound","rise":10,
           "mask":{"areas":[{"kind":"ellipse","at":[-24.5,-24.5],"rx":7,"rz":7}],"mirror":true}}]}
        """);

        int Top(int x, int z) => columns.Single(column => column.X == x && column.Z == z).YTop;

        // (-25, -25) stands on the knoll; the other three are its rot_90, rot_180 and rot_270 images, taken
        // on the cell's centre the way every site that fans a footprint takes them.
        var stated = Top(-25, -25);
        await Assert.That(stated).IsGreaterThan(4);
        await Assert.That(Top(24, -25)).IsEqualTo(stated);
        await Assert.That(Top(24, 24)).IsEqualTo(stated);
        await Assert.That(Top(-25, 24)).IsEqualTo(stated);
    }
}
