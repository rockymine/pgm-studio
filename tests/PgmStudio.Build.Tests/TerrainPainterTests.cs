using PgmStudio.Build.Paint;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Library;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Tests;

/// <summary>
/// Terrain painting: the pure band resolver over synthetic
/// column profiles, and the whole pass over built worlds. The canonical oracle is the nine-tall void edge —
/// 1 bedrock / 7 wall / 1 rim, bottom to top.
/// </summary>
public sealed class TerrainPainterTests
{
    private static ColumnProfile VoidEdge(int top) => new(top, VoidEdge: true, OpenEdge: true, ClosedEdge: true, VoidDrop: 1, TerrainDrop: -1);
    private static ColumnProfile Interior(int top) => new(top, VoidEdge: false, OpenEdge: false, ClosedEdge: false, VoidDrop: -1, TerrainDrop: -1);
    // an edge whose only drop is onto lower terrain `neighbourTop` — a plateau standing on a plateau, never
    // touching the void, which is what the three rim modes disagree about.
    private static ColumnProfile TerrainStep(int top, int neighbourTop)
        => new(top, VoidEdge: false, OpenEdge: true, ClosedEdge: true, VoidDrop: -1, TerrainDrop: neighbourTop);

    // A theme with a distinct, deterministic material in every bucket — what the whole-world paint tests below
    // check the routing against, since the built-in default does not tell buckets apart by colour.
    private static readonly TerrainTheme Themed = TerrainTheme.Default with
    {
        Rim = new BucketSetting(new SolidMaterial(Blocks.QuartzBlock)),
        Surface = new BucketSetting(new BandedMaterial(new BandStack(
            [new Band(new SolidMaterial(Blocks.Grass), 1), new Band(new SolidMaterial(Blocks.Dirt), 2)])), Depth: 3),
        Wall = new SolidMaterial(Blocks.StainedClay, 8),
    };

    // ── the resolver (pure) ────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Void_edge_splits_one_bedrock_seven_wall_one_rim()
    {
        var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default);
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 8, TerrainBucket.Wall),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Interior_is_bedrock_then_fill_then_a_three_deep_surface_stack()
    {
        // the surface claims its configured depth (3), fill takes the middle.
        var bands = TerrainPainter.Resolve(Interior(9), TerrainTheme.Default with { Surface = TerrainTheme.Default.Surface with { Depth = 3 } });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 6, TerrainBucket.Fill),
            new BucketSpan(6, 9, TerrainBucket.Surface),
        });
    }

    [Test]
    public async Task Rim_depth_takes_more_top_blocks_and_the_wall_takes_the_rest()
    {
        var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default with { Rim = TerrainTheme.Default.Rim with { Depth = 3 } });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 6, TerrainBucket.Wall),
            new BucketSpan(6, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task A_one_block_terrain_step_is_pure_rim_no_wall()
    {
        // surface 9 dropping to a neighbour at 8: after the 1-block rim there is no exposed riser.
        var bands = TerrainPainter.Resolve(TerrainStep(9, 8), TerrainTheme.Default);
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 8, TerrainBucket.Fill),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task A_four_block_terrain_step_walls_its_three_exposed_courses()
    {
        // surface 9 dropping to a neighbour at 5: rim at 8, wall 5..7, fill below.
        var bands = TerrainPainter.Resolve(TerrainStep(9, 5), TerrainTheme.Default);
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 5, TerrainBucket.Fill),
            new BucketSpan(5, 8, TerrainBucket.Wall),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Wall_on_terrain_faces_off_leaves_the_internal_riser_as_fill()
    {
        var bands = TerrainPainter.Resolve(TerrainStep(9, 5), TerrainTheme.Default with { WallOnTerrainFaces = false });
        // no void drop, so with terrain faces off there is no wall — rim on top, everything below is fill.
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 8, TerrainBucket.Fill),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Bedrock_thickness_eats_into_the_paintable_stone()
    {
        var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default with { Bedrock = BedrockSpec.Absolute(3) });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 3, TerrainBucket.Bedrock),
            new BucketSpan(3, 8, TerrainBucket.Wall),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Terrain_relative_bedrock_keeps_a_constant_painted_depth()
    {
        // a fixed 4-deep painted shell: a tall column carries thick bedrock beneath it.
        var bands = TerrainPainter.Resolve(VoidEdge(12), TerrainTheme.Default with { Bedrock = BedrockSpec.TerrainRelative(4) });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 8, TerrainBucket.Bedrock),
            new BucketSpan(8, 11, TerrainBucket.Wall),
            new BucketSpan(11, 12, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Bedrock_as_tall_as_the_column_stops_rim_and_wall()
    {
        var bands = TerrainPainter.Resolve(VoidEdge(4), TerrainTheme.Default with { Bedrock = BedrockSpec.Absolute(4) });
        await Assert.That(bands).IsEquivalentTo(new[] { new BucketSpan(0, 4, TerrainBucket.Bedrock) });
    }

    [Test]
    public async Task Boundary_rim_lips_a_structure_facing_edge_that_drop_leaves_bare()
    {
        // a cell facing only a structure (a plateau boundary, no drop): drop ⇒ surface top, boundary ⇒ rim.
        var facingStructure = new ColumnProfile(9, VoidEdge: false, OpenEdge: false, ClosedEdge: true, VoidDrop: -1, TerrainDrop: -1);
        var drop = TerrainPainter.Resolve(facingStructure, TerrainTheme.Default);
        var boundary = TerrainPainter.Resolve(facingStructure, TerrainTheme.Default with { RimEdges = RimEdges.Boundary });
        await Assert.That(drop[^1].Bucket).IsEqualTo(TerrainBucket.Surface);
        await Assert.That(boundary[^1].Bucket).IsEqualTo(TerrainBucket.Rim);
    }

    [Test]
    public async Task A_void_only_rim_caps_the_outside_and_leaves_every_tread_of_a_staircase_bare()
    {
        // The case the mode exists for: shapes stacked into a staircase are open-edged at every tread, so the
        // default rim draws a lip on each one. Void-only asks the narrower question and finds only the outside.
        var theme = TerrainTheme.Default with { RimEdges = RimEdges.Void };
        var tread = TerrainPainter.Resolve(TerrainStep(9, 5), theme);
        var outside = TerrainPainter.Resolve(VoidEdge(9), theme);

        await Assert.That(tread[^1].Bucket).IsEqualTo(TerrainBucket.Surface);   // the tread keeps its surface
        await Assert.That(outside[^1].Bucket).IsEqualTo(TerrainBucket.Rim);     // the true outside is capped
        // The wall is the rim's own question, so the tread's riser is walled either way.
        await Assert.That(tread.Any(band => band.Bucket == TerrainBucket.Wall)).IsTrue();
    }

    [Test]
    public async Task Every_rim_mode_caps_the_void_because_the_edge_tests_nest()
    {
        foreach (var mode in new[] { RimEdges.Void, RimEdges.Drop, RimEdges.Boundary })
        {
            var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default with { RimEdges = mode });
            await Assert.That(bands[^1].Bucket).IsEqualTo(TerrainBucket.Rim);
        }
    }

    [Test]
    public async Task A_staircase_of_stacked_plateaus_is_void_edged_only_around_its_outside()
    {
        // The profile half of the same claim, over a real world rather than a hand-built column: three treads,
        // each a block taller than the last, with void all around. Every tread edge is an open edge; only the
        // footprint's own border touches the void.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 9; x++)
        for (var z = 0; z < 9; z++)
            columns.Add(Seg(x, z, 1, 9 + x / 3));       // three 3-wide treads at 9, 10 and 11
        var terrain = TerrainBuilder.Build(columns);
        var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop);

        // The high side of the step between the first and second tread (x = 3, looking down onto x = 2) —
        // well inside the board, so its only edge is the drop.
        await Assert.That(profile.TryGetColumn((3, 4), out var tread)).IsTrue();
        await Assert.That(tread.OpenEdge).IsTrue();
        await Assert.That(tread.VoidEdge).IsFalse();

        // The board's own border.
        await Assert.That(profile.TryGetColumn((0, 4), out var border)).IsTrue();
        await Assert.That(border.VoidEdge).IsTrue();
    }

    /// <summary>
    /// <b>The inward walk crosses an elevation step</b> — the author's call, and the one thing about the inset
    /// that a flat board cannot demonstrate. The same three-tread staircase: only its outer face seeds, so the
    /// count runs across the treads and up the hill rather than restarting at each of them.
    ///
    /// <para>The middle column is what tells the two readings apart. Walked from the outer face alone it is
    /// four steps in from the border; had every tread edge seeded its own ring 0 it would be one, since a tread
    /// is three wide. Four and not one is the reading, so bands stay available on ground that is not flat.</para>
    /// </summary>
    [Test]
    public async Task The_inward_walk_runs_across_a_tread_rather_than_restarting_on_it()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 9; x++)
        for (var z = 0; z < 9; z++)
            columns.Add(Seg(x, z, 1, 9 + x / 3));       // three 3-wide treads at 9, 10 and 11
        var terrain = TerrainBuilder.Build(columns);
        var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop);

        // The outer face is nought all the way round, whichever tread it falls on.
        foreach (var cell in new[] { (0, 4), (8, 4), (4, 0), (4, 8) })
        {
            await Assert.That(profile.TryGetColumn(cell, out var edge)).IsTrue();
            await Assert.That((cell, edge.Inset)).IsEqualTo((cell, 0));
        }

        // Straight in from the border, counting on past two tread boundaries (x = 2|3 and x = 5|6).
        foreach (var (cell, expected) in new (Column, int)[] { ((1, 4), 1), ((2, 4), 2), ((3, 4), 3), ((4, 4), 4) })
        {
            await Assert.That(profile.TryGetColumn(cell, out var column)).IsTrue();
            await Assert.That((cell, column.Inset)).IsEqualTo((cell, expected));
        }

        // And the step itself is still an open edge — the inset is a second axis beside the edge tests, not a
        // replacement for them, so nothing a rim mode reads has moved.
        await Assert.That(profile.TryGetColumn((3, 4), out var tread)).IsTrue();
        await Assert.That(tread.OpenEdge).IsTrue();
        await Assert.That(tread.VoidEdge).IsFalse();
    }

    // ── bucket toggles: fill is the required fallback down the chain ──────────────────────────────

    [Test]
    public async Task Rim_off_lets_the_surface_stack_read_right_up_to_the_edge_lip()
    {
        // an edge with the rim disabled falls to the surface stack (depth 3), the wall still rises below it.
        var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default with
        {
            Rim = TerrainTheme.Default.Rim with { Enabled = false },
            Surface = TerrainTheme.Default.Surface with { Depth = 3 },
        });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 6, TerrainBucket.Wall),
            new BucketSpan(6, 9, TerrainBucket.Surface),
        });
    }

    [Test]
    public async Task Rim_and_surface_both_off_leaves_the_edge_top_as_wall_over_fill()
    {
        // rim and surface off: the top course chain bottoms out at fill, so the wall claims the whole riser.
        var theme = TerrainTheme.Default with
        {
            Rim = TerrainTheme.Default.Rim with { Enabled = false },
            Surface = TerrainTheme.Default.Surface with { Enabled = false },
        };
        var bands = TerrainPainter.Resolve(VoidEdge(9), theme);
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 9, TerrainBucket.Wall),
        });
    }

    [Test]
    public async Task Wall_off_turns_the_riser_to_fill_under_the_rim()
    {
        var bands = TerrainPainter.Resolve(VoidEdge(9), TerrainTheme.Default with { WallEnabled = false });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 8, TerrainBucket.Fill),
            new BucketSpan(8, 9, TerrainBucket.Rim),
        });
    }

    [Test]
    public async Task Surface_off_leaves_an_interior_all_fill_above_bedrock()
    {
        var bands = TerrainPainter.Resolve(Interior(9), TerrainTheme.Default with { Surface = TerrainTheme.Default.Surface with { Enabled = false } });
        await Assert.That(bands).IsEquivalentTo(new[]
        {
            new BucketSpan(0, 1, TerrainBucket.Bedrock),
            new BucketSpan(1, 9, TerrainBucket.Fill),
        });
    }

    // ── the whole pass over a built world ──────────────────────────────────────────────────────────────

    [Test]
    public async Task Painting_a_plateau_writes_rim_wall_grass_and_leaves_bedrock()
    {
        // a solid 5×5 plateau, surface top 9, surrounded by void.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));
        var terrain = TerrainBuilder.Build(columns);
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, Themed);

        var w = terrain.World;
        // interior column (2,2): grass over two dirt (the themed surface stack), stone fill, bedrock floor.
        await Assert.That(w.GetBlock(2, 8, 2)).IsEqualTo((Blocks.Grass, 0));
        await Assert.That(w.GetBlock(2, 7, 2)).IsEqualTo((Blocks.Dirt, 0));
        await Assert.That(w.GetBlock(2, 6, 2)).IsEqualTo((Blocks.Dirt, 0));
        await Assert.That(w.GetBlock(2, 4, 2)).IsEqualTo((Blocks.Stone, 0));
        await Assert.That(w.GetBlock(2, 0, 2)).IsEqualTo((Blocks.Bedrock, 0));
        // edge column (0,2): quartz rim on top, clay wall below (neutral grey with no team map), bedrock floor.
        await Assert.That(w.GetBlock(0, 8, 2)).IsEqualTo((Blocks.QuartzBlock, 0));
        await Assert.That(w.GetBlock(0, 5, 2)).IsEqualTo((Blocks.StainedClay, 8));
        await Assert.That(w.GetBlock(0, 0, 2)).IsEqualTo((Blocks.Bedrock, 0));
    }

    [Test]
    public async Task Every_painted_block_lies_in_one_paint_step_named_by_its_theme_band_and_rule()
    {
        // The same plateau, with a rule laying sand on the columns west of x 2 only.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));
        var terrain = TerrainBuilder.Build(columns);
        var rule = new PaintRule(new SolidMaterial(Blocks.Sand),
            [new CellsMask(new HashSet<Column>([(0, 2), (1, 2)])), new DepthMask(1)], Id: "beach");
        var record = terrain.Record;
        TerrainPainter.Paint(terrain.World, record,
            new Dictionary<string, IReadOnlyDictionary<Column, int>> { ["ground"] = terrain.SurfaceTop },
            (_, _, _) => new CellPaint(Themed, Rules: [rule], Name: "plateau"));

        var paint = record.Steps.Single(step => step.Piece == new PieceId(PieceKinds.Paint, "plateau", 0));
        await Assert.That(paint.Coloured.Select(part => part.Name).Distinct().Count()).IsEqualTo(paint.Coloured.Count);
        await Assert.That(record.BlockAt(2, 8, 2)?.Colour).IsEqualTo("surface");
        await Assert.That(record.BlockAt(2, 4, 2)?.Colour).IsEqualTo("fill");
        await Assert.That(record.BlockAt(0, 8, 0)?.Colour).IsEqualTo("rim");
        // The rule lays the one top course over the surface band, so that course is a part of its own.
        await Assert.That(record.BlockAt(1, 8, 2)?.Colour).IsEqualTo("surface rule beach");
        await Assert.That(record.BlockAt(1, 7, 2)?.Colour).IsEqualTo("surface");
        await Assert.That(terrain.World.GetBlock(1, 8, 2)).IsEqualTo((Blocks.Sand, 0));
        var painted = 0;
        for (var x = 0; x < 5; x++)
            for (var z = 0; z < 5; z++)
                for (var y = 0; y < 10; y++)
                {
                    await Assert.That(paint.Coloured.Count(part => part.Columns.GetValueOrDefault((x, z)).Contains(y))).IsLessThanOrEqualTo(1);
                    if (terrain.World.GetBlock(x, y, z) is not ((Blocks.Bedrock, 0) or (0, 0))) painted++;
                }
        await Assert.That(paint.Coloured.Sum(part => part.Columns.Values.Sum(set => set.Count))).IsEqualTo(painted);
    }

    // ── team tint (a material, on any bucket) ────────────────────────────────────────────────────────

    [Test]
    public async Task Team_tint_takes_the_team_damage_and_falls_back_to_neutral()
    {
        var tint = new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.StainedClay, 8));
        await Assert.That(tint.Resolve(new BucketContext(0, 0, 0, TerrainBucket.Wall, 0, TeamData: 14)))
            .IsEqualTo((Blocks.StainedClay, 14));
        await Assert.That(tint.Resolve(new BucketContext(0, 0, 0, TerrainBucket.Wall, 0, TeamData: -1)))
            .IsEqualTo((Blocks.StainedClay, 8));
    }

    [Test]
    public async Task Team_tint_nested_in_a_layer_stack_keeps_the_cell_team()
    {
        // a team-tinted layer inside a stack still reads the cell's team from the shared context.
        var banded = new BandedMaterial(new BandStack([new Band(new SolidMaterial(Blocks.Grass), 1), new Band(new TeamTintedMaterial(Blocks.Wool, new SolidMaterial(Blocks.Dirt)), 2)]));
        await Assert.That(banded.Resolve(new BucketContext(0, 0, 0, TerrainBucket.Surface, 0, TeamData: 3))).IsEqualTo((Blocks.Grass, 0));
        await Assert.That(banded.Resolve(new BucketContext(0, 0, 0, TerrainBucket.Surface, 1, TeamData: 3))).IsEqualTo((Blocks.Wool, 3));
    }

    [Test]
    public async Task A_team_tinted_wall_paints_the_team_colour_and_neutral_grey_off_team()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));

        var red = Build(columns);
        TerrainPainter.Paint(red.World, red.Record, red.SurfaceTop, SeedFolder.Meadow, teamDamageAt: (_, _) => 14);
        await Assert.That(red.World.GetBlock(0, 5, 2)).IsEqualTo((Blocks.StainedClay, 14));   // wall = red clay

        var neutral = Build(columns);
        TerrainPainter.Paint(neutral.World, neutral.Record, neutral.SurfaceTop, SeedFolder.Meadow);            // no team map
        await Assert.That(neutral.World.GetBlock(0, 5, 2)).IsEqualTo((Blocks.StainedClay, 8));  // wall = neutral grey
    }

    [Test]
    public async Task Team_tint_applies_to_any_bucket_not_just_the_wall()
    {
        // a theme whose rim is team-tinted wool proves the tint is a general material, not wall-only.
        var theme = TerrainTheme.Default with { Rim = TerrainTheme.Default.Rim with { Material = new TeamTintedMaterial(Blocks.Wool, new SolidMaterial(Blocks.QuartzBlock)) } };
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));
        var built = Build(columns);
        TerrainPainter.Paint(built.World, built.Record, built.SurfaceTop, theme, teamDamageAt: (_, _) => 5);
        await Assert.That(built.World.GetBlock(0, 8, 2)).IsEqualTo((Blocks.Wool, 5));   // rim = team wool
    }

    private static BuiltTerrain Build(List<ColumnSegment> columns) => TerrainBuilder.Build(columns);

    [Test]
    public async Task The_painter_never_touches_a_stamped_structure_column()
    {
        // a 5×5 plateau; overwrite one column's surface block with bedrock to stand in for a stamp.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));
        var terrain = TerrainBuilder.Build(columns);
        // a "structure": bedrock all the way up the (2,2) column, taller than the terrain.
        for (var y = 0; y <= 12; y++) terrain.World.SetBlock(2, y, 2, Blocks.Bedrock);

        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, Themed);

        var w = terrain.World;
        // the structure column is untouched — still bedrock at its surface, not grass/rim.
        await Assert.That(w.GetBlock(2, 8, 2)).IsEqualTo((Blocks.Bedrock, 0));
        // its terrain neighbour (2,1) is not walled toward it (structure seals the face) and, being interior
        // to the void otherwise, keeps a grass surface rather than a clay riser toward the structure.
        await Assert.That(w.GetBlock(2, 8, 1)).IsEqualTo((Blocks.Grass, 0));
    }

    /// <summary>
    /// The stone-only rule is taken course by course, not column by column: a room's plate is one stated
    /// course and everything under it is ground. A column excluded whole would leave the plinth a room stands
    /// on as raw stone all the way down, which on a raised piece is the platform's whole outside face.
    /// </summary>
    [Test]
    public async Task A_stamped_top_course_still_leaves_the_ground_under_it_painted()
    {
        // a 5×5 plateau; a one-course plate — bedrock at the surface block alone — on an interior column and
        // on an edge column, which is the face a raised piece shows.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
            columns.Add(Seg(x, z, 1, 9));
        var terrain = TerrainBuilder.Build(columns);
        terrain.World.SetBlock(2, 8, 2, Blocks.Bedrock);
        terrain.World.SetBlock(0, 8, 2, Blocks.Bedrock);

        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, Themed);

        var w = terrain.World;
        // the plate stays exactly as it was stamped, on both.
        await Assert.That(w.GetBlock(2, 8, 2)).IsEqualTo((Blocks.Bedrock, 0));
        await Assert.That(w.GetBlock(0, 8, 2)).IsEqualTo((Blocks.Bedrock, 0));
        // interior: the surface stack carries on under it rather than stopping at raw stone.
        await Assert.That(w.GetBlock(2, 7, 2)).IsEqualTo((Blocks.Dirt, 0));
        await Assert.That(w.GetBlock(2, 6, 2)).IsEqualTo((Blocks.Dirt, 0));
        // edge: the face reads as the wall it is, the same clay its unstamped neighbour shows.
        await Assert.That(w.GetBlock(0, 5, 2)).IsEqualTo((Blocks.StainedClay, 8));
        await Assert.That(w.GetBlock(0, 5, 3)).IsEqualTo((Blocks.StainedClay, 8));
        // and the bedrock floor is still the bedrock floor.
        await Assert.That(w.GetBlock(2, 0, 2)).IsEqualTo((Blocks.Bedrock, 0));
    }

    /// <summary>
    /// The whole point of routing both callers through <see cref="TerrainPainter.ColumnBlocks"/>: a top-down
    /// preview that resolves only each column's top block must name the same block the full paint writes
    /// there. If these two ever diverge, the preview stops being a preview — so the agreement is asserted over
    /// a board with rims, walls, plateau steps and a team tint, on every cell rather than a sample.
    /// </summary>
    [Test]
    public async Task A_columns_top_block_is_what_the_full_paint_writes_on_top()
    {
        // Two plateaus side by side, so the board carries void rims, a terrain step and interiors at once.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 12; x++)
        for (var z = 0; z < 12; z++)
            columns.Add(Seg(x, z, 1, x < 6 ? 9 : 14));
        var terrain = TerrainBuilder.Build(columns);
        int TeamAt(int x, int z) => x < 6 ? 14 : 11;   // a tint that differs across the two plateaus

        var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop);
        var tops = profile.Columns().ToDictionary(
            c => c.Cell,
            c => TerrainPainter.TopBlock(c.Cell.X, c.Cell.Z, c.Profile, TerrainTheme.Default, TeamAt(c.Cell.X, c.Cell.Z)));

        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, TerrainTheme.Default, TeamAt);

        await Assert.That(tops.Count).IsGreaterThan(100);   // the whole board, not a corner of it
        foreach (var (cell, top) in tops)
        {
            await Assert.That(top).IsNotNull();
            await Assert.That(terrain.World.GetBlock(cell.X, top!.Value.Y, cell.Z))
                .IsEqualTo((top.Value.Id, top.Value.Data));
            // and it really is the column's top: nothing solid sits above it.
            await Assert.That(terrain.World.GetBlock(cell.X, top.Value.Y + 1, cell.Z).Id).IsEqualTo(0);
        }
    }

    // ── the inset is carried and not yet spent ──────────────────────────────────────────────────────
    /// <summary>The guarantee that adding the inward axis to <see cref="ColumnProfile"/> moved no paint: the
    /// resolver is handed two profiles differing in nothing but <c>Inset</c> and answers the same bands. The
    /// field is measured for the authored shape that will read it and nothing reads it yet, so
    /// a theme applied to a shape resolves exactly as it did before the axis existed.</summary>
    [Test]
    [Arguments(-1)]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(7)]
    public async Task A_theme_resolves_the_same_bands_whatever_the_inset_says(int inset)
    {
        foreach (var theme in new[] { TerrainTheme.Default })
        foreach (var baseline in new[] { VoidEdge(9), Interior(9), TerrainStep(12, 9) })
        {
            var withInset = baseline with { Inset = inset };
            await Assert.That((inset, TerrainPainter.Resolve(withInset, theme)))
                .IsEquivalentTo((inset, TerrainPainter.Resolve(baseline, theme)));
        }
    }

    // ── a band stack read inward ─────────────────────────────────────────────────
    /// <summary>A rim, two rings of the next block, a checkered ring, five of a field, and then nothing —
    /// the author's own sequence, resolved straight off the axis. The stack is the same
    /// <see cref="BandedMaterial"/> a depth reading uses; only <see cref="BandAxis"/> differs.</summary>
    private static BandedMaterial RingStack() => new(
        new BandStack(
            [
                new Band(new SolidMaterial(4, 0), 1),        // ring 0
                new Band(new SolidMaterial(98, 0), 2),       // rings 1-2
                new Band(new SolidMaterial(159, 15), 1),     // ring 3
                new Band(new SolidMaterial(2, 0), 5),        // rings 4-8
            ],
            BandEnding.HandOver),
        BandAxis.Inward,
        Beyond: new SolidMaterial(3, 0));

    [Test]
    [Arguments(0, 4)]
    [Arguments(1, 98)]
    [Arguments(2, 98)]
    [Arguments(3, 159)]
    [Arguments(4, 2)]
    [Arguments(8, 2)]
    [Arguments(9, 3)]      // past the last band: handed over
    [Arguments(30, 3)]
    public async Task An_inward_stack_reads_the_ring_and_hands_over_past_its_last_band(int inset, int expected)
    {
        var ctx = new BucketContext(0, 9, 0, TerrainBucket.Surface, DepthFromTop: 0, Inset: inset);
        await Assert.That((inset, RingStack().Resolve(ctx).Id)).IsEqualTo((inset, expected));
    }

    [Test]
    public async Task An_inward_stack_ignores_the_depth_the_column_is_at()
    {
        // The axis is the point: two cells of one column, three courses apart, are in the same ring and answer
        // the same block. A depth stack would have moved between bands over that distance.
        var ring = RingStack();
        var top = ring.Resolve(new BucketContext(0, 9, 0, TerrainBucket.Surface, DepthFromTop: 0, Inset: 1));
        var lower = ring.Resolve(new BucketContext(0, 6, 0, TerrainBucket.Surface, DepthFromTop: 3, Inset: 1));
        await Assert.That(lower).IsEqualTo(top);
    }

    [Test]
    public async Task Off_the_footprint_an_inward_stack_answers_what_lies_beyond_it()
    {
        // Inset is -1 where there is no ring to be in, which is not the same as being past the last band —
        // the stack is never asked, and a stack without a Beyond falls to stone the way every unclaimed
        // block already does.
        await Assert.That(RingStack().Resolve(
            new BucketContext(0, 9, 0, TerrainBucket.Surface, 0, Inset: -1)).Id).IsEqualTo(3);
        await Assert.That(new BandedMaterial(new BandStack([new Band(new SolidMaterial(4, 0), 1)]), BandAxis.Inward)
            .Resolve(new BucketContext(0, 9, 0, TerrainBucket.Surface, 0, Inset: -1)).Id).IsEqualTo(Blocks.Stone);
    }

    [Test]
    public async Task A_depth_stack_is_unchanged_by_the_axis_existing()
    {
        // The default is what every banded material always meant, so an unmarked stack still reads downward.
        var depth = new BandedMaterial(new BandStack(
            [new Band(new SolidMaterial(2, 0), 1), new Band(new SolidMaterial(3, 0), 2)]));
        foreach (var (fromTop, expected) in new[] { (0, 2), (1, 3), (2, 3), (9, 3) })
            await Assert.That((fromTop, depth.Resolve(
                new BucketContext(0, 9, 0, TerrainBucket.Surface, fromTop, Inset: 0)).Id)).IsEqualTo((fromTop, expected));
    }

    [Test]
    public async Task The_two_axes_compose_so_only_the_top_course_is_ringed()
    {
        // How a ring set is restricted to the top course without a knob: a depth stack whose first band is one
        // course thick and is itself the inward stack, with dirt under it. The top course rings; the courses
        // below it are dirt, which is what keeps a grass ring one block thick.
        var surface = new BandedMaterial(new BandStack(
            [new Band(RingStack(), 1), new Band(new SolidMaterial(3, 0), 2)]));

        await Assert.That(surface.Resolve(new BucketContext(0, 9, 0, TerrainBucket.Surface, 0, Inset: 0)).Id).IsEqualTo(4);
        await Assert.That(surface.Resolve(new BucketContext(0, 8, 0, TerrainBucket.Surface, 1, Inset: 0)).Id).IsEqualTo(3);
        await Assert.That(surface.Resolve(new BucketContext(0, 7, 0, TerrainBucket.Surface, 2, Inset: 0)).Id).IsEqualTo(3);
    }

    [Test]
    public async Task An_inward_stack_round_trips_through_the_theme_json()
    {
        // The axis and the beyond are what the schema gained, so both have to survive being stored.
        var theme = TerrainTheme.Default with { Surface = new BucketSetting(RingStack(), 1, Enabled: true) };
        var json = TerrainThemeJson.Serialize(theme);

        await Assert.That(json).Contains("\"axis\":\"inward\"");
        await Assert.That(json).Contains("\"ending\":\"handOver\"");
        await Assert.That(TerrainThemeJson.Deserialize(json)).IsEqualTo(theme);
    }

    [Test]
    public async Task A_stored_theme_written_before_the_axis_existed_still_reads_as_depth()
    {
        // Purely additive: a banded material with no axis is the depth reading it always was, so nothing
        // already stored has to be rewritten.
        const string json = """
            {"surface":{"material":{"kind":"banded","stack":{"bands":[{"material":{"kind":"solid","id":2,"data":0},"thickness":1}]}},"depth":1,"enabled":true}}
            """;
        var theme = TerrainThemeJson.Deserialize(json);
        var banded = (BandedMaterial)theme.Surface.Material;

        await Assert.That(banded.Axis).IsEqualTo(BandAxis.Depth);
        await Assert.That(banded.Beyond).IsNull();
    }

    /// <summary>
    /// <b>Ground something rests on is not open ground</b>. A 7×7 ground to y4 with a wall layer standing
    /// on its middle row from y5: the ground's courses under the wall take no surface, so where the row meets
    /// the void its face is wall material all the way up and where it is buried it is fill — never a stripe of
    /// turf between two rocks. Its open neighbours keep their surface, and a <c>boundary</c> rim lips them
    /// along the wall the way it lips a structure.
    /// </summary>
    [Test]
    public async Task Ground_under_another_layers_stone_takes_no_surface_and_bounds_its_neighbours()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 7; x++)
        for (var z = 0; z < 7; z++)
        {
            columns.Add(new ColumnSegment(x, z, 1, 5, "ground"));
            if (z == 3) columns.Add(new ColumnSegment(x, z, 5, 9, "wall"));
        }
        var terrain = TerrainBuilder.Build(columns);
        var ground = TerrainTheme.Default with
        {
            RimEdges = RimEdges.Boundary,
            Rim = new BucketSetting(new SolidMaterial(Blocks.QuartzBlock)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Grass)),
            Wall = new SolidMaterial(Blocks.HardenedClay),
            Fill = new SolidMaterial(Blocks.Dirt),
        };
        var rock = TerrainTheme.Default with
        {
            Rim = new BucketSetting(new SolidMaterial(Blocks.Cobblestone)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Cobblestone)),
            Wall = new SolidMaterial(Blocks.Cobblestone),
            Fill = new SolidMaterial(Blocks.Cobblestone),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "ground" ? ground : rock), floorByLayer: terrain.FloorByLayer);

        await Assert.That(terrain.World.GetBlock(3, 4, 3).Id).IsEqualTo(Blocks.Dirt);
        await Assert.That(terrain.World.GetBlock(0, 4, 3).Id).IsEqualTo(Blocks.HardenedClay);
        await Assert.That(terrain.World.GetBlock(3, 4, 1).Id).IsEqualTo(Blocks.Grass);
        await Assert.That(terrain.World.GetBlock(3, 4, 2).Id).IsEqualTo(Blocks.QuartzBlock);
    }

    /// <summary>
    /// <b>A thing that does not fill its block leaves the ground's top to the ground</b>. A 7×7
    /// ground to y4 in grass over dirt with a thing layer standing on its middle cell from y5: a ladder there
    /// hides nothing, so the course under it is grass like its neighbours', where a whole block there takes
    /// the fill.
    /// </summary>
    [Test]
    [Arguments(Blocks.Ladder, Blocks.Grass)]
    [Arguments(Blocks.Cobblestone, Blocks.Dirt)]
    public async Task Ground_under_a_made_block_keeps_its_top_unless_the_block_is_whole(int made, int under)
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 7; x++)
        for (var z = 0; z < 7; z++)
            columns.Add(new ColumnSegment(x, z, 1, 5, "ground"));
        columns.Add(new ColumnSegment(3, 3, 5, 6, "thing"));
        var terrain = TerrainBuilder.Build(columns);
        var meadow = TerrainTheme.Default with
        {
            Surface = new BucketSetting(new SolidMaterial(Blocks.Grass)),
            Fill = new SolidMaterial(Blocks.Dirt),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "ground" ? meadow : TerrainTheme.OfMaterial(new SolidMaterial(made), meadow)),
                             floorByLayer: terrain.FloorByLayer, thingLayers: new HashSet<string> { "thing" });

        await Assert.That(terrain.World.GetBlock(3, 5, 3).Id).IsEqualTo(made);
        await Assert.That(terrain.World.GetBlock(3, 4, 3).Id).IsEqualTo(under);
        await Assert.That(terrain.World.GetBlock(3, 4, 1).Id).IsEqualTo(Blocks.Grass);
    }

    /// <summary>
    /// <b>A thing is what it is stated to be in every course it spans, the ground's included.</b> A made
    /// layer of sand one course deep laid into a sandstone ground's top course comes out sand there — which is
    /// what a cactus needs under it — because thing layers are painted before the ground.
    /// </summary>
    [Test]
    public async Task A_made_block_laid_into_the_grounds_top_course_is_the_made_block()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 7; x++)
        for (var z = 0; z < 7; z++)
            columns.Add(new ColumnSegment(x, z, 1, 5, "ground"));
        columns.Add(new ColumnSegment(3, 3, 4, 5, "bed"));
        var terrain = TerrainBuilder.Build(columns);
        var desert = TerrainTheme.Default with
        {
            Surface = new BucketSetting(new SolidMaterial(Blocks.Sandstone)),
            Fill = new SolidMaterial(Blocks.Sandstone),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "ground" ? desert : TerrainTheme.OfMaterial(new SolidMaterial(Blocks.Sand), desert)),
                             floorByLayer: terrain.FloorByLayer, thingLayers: new HashSet<string> { "bed" });

        await Assert.That(terrain.World.GetBlock(3, 4, 3).Id).IsEqualTo(Blocks.Sand);
        await Assert.That(terrain.World.GetBlock(3, 3, 3).Id).IsEqualTo(Blocks.Sandstone);
        await Assert.That(terrain.World.GetBlock(2, 4, 3).Id).IsEqualTo(Blocks.Sandstone);
    }

    /// <summary>
    /// <b>Under a wall the whole surface stack is skipped, not its top course alone</b>. Grass over two
    /// dirt is a surface three deep; where the wall layer stands on it none of the three is laid, so the
    /// column goes straight to the stone fill beneath, while the open ground beside it keeps grass over dirt.
    /// </summary>
    [Test]
    public async Task A_surface_stack_several_courses_deep_is_skipped_whole_under_a_wall()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 7; x++)
        for (var z = 0; z < 7; z++)
        {
            columns.Add(new ColumnSegment(x, z, 1, 6, "ground"));
            if (z == 3) columns.Add(new ColumnSegment(x, z, 6, 9, "wall"));
        }
        var terrain = TerrainBuilder.Build(columns);
        var meadow = TerrainTheme.Default with
        {
            Surface = new BucketSetting(new BandedMaterial(new BandStack(
                [new Band(new SolidMaterial(Blocks.Grass), 1), new Band(new SolidMaterial(Blocks.Dirt), 2)])), Depth: 3),
            Wall = new SolidMaterial(Blocks.Stone),
            Fill = new SolidMaterial(Blocks.Stone),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "ground" ? meadow : TerrainTheme.Default), floorByLayer: terrain.FloorByLayer);

        foreach (var y in (int[])[3, 4, 5])
            await Assert.That(terrain.World.GetBlock(3, y, 3).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(terrain.World.GetBlock(3, 5, 1).Id).IsEqualTo(Blocks.Grass);
        await Assert.That(terrain.World.GetBlock(3, 4, 1).Id).IsEqualTo(Blocks.Dirt);
    }

    /// <summary>
    /// <b>A lower layer finished in a stone variant is finished.</b> Stone's id is shared by granite, diorite,
    /// andesite and their polished forms, so a stone-only test that reads the id alone counts a finished
    /// course as unpainted ground and the next layer's pass writes through it — a plinth in polished diorite
    /// comes back in whatever the thing standing on it is made of.
    ///
    /// <para>A plinth to y5 and a wool block on it from y6, painted in document order. The wool layer's fill
    /// band covers the whole column, so its only reason to leave y1–4 alone is that the plinth's pass already
    /// claimed them.</para>
    /// </summary>
    [Test]
    public async Task A_course_finished_in_a_stone_variant_is_not_repainted_by_the_layer_above()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
        {
            columns.Add(new ColumnSegment(x, z, 1, 6, "plinth"));
            columns.Add(new ColumnSegment(x, z, 6, 10, "block"));
        }
        var terrain = TerrainBuilder.Build(columns);

        var diorite = TerrainTheme.Default with
        {
            Rim = new BucketSetting(new SolidMaterial(Blocks.Stone, 4)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Stone, 4)),
            Wall = new SolidMaterial(Blocks.Stone, 3),
            Fill = new SolidMaterial(Blocks.Stone, 3),
        };
        var wool = TerrainTheme.Default with
        {
            Rim = new BucketSetting(new SolidMaterial(Blocks.Wool, 14)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Wool, 14)),
            Wall = new SolidMaterial(Blocks.Wool, 14),
            Fill = new SolidMaterial(Blocks.Wool, 14),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "plinth" ? diorite : wool));

        // The plinth keeps its own courses; the block rests on its top one, so that course is fill.
        await Assert.That(terrain.World.GetBlock(2, 3, 2)).IsEqualTo((Blocks.Stone, 3));
        await Assert.That(terrain.World.GetBlock(2, 5, 2)).IsEqualTo((Blocks.Stone, 3));
        // And what stands on it is still wool.
        await Assert.That(terrain.World.GetBlock(2, 7, 2)).IsEqualTo((Blocks.Wool, 14));
        await Assert.That(terrain.World.GetBlock(2, 9, 2)).IsEqualTo((Blocks.Wool, 14));
    }

    /// <summary>
    /// <b>The stack paints from its bottom up, whatever order the document lists it in.</b> Each pass paints
    /// its column from the bedrock course upward, so a storey painted before the one it stands over finds
    /// that ground already finished and leaves it alone — and the storey under it never gets its own bands.
    /// A compile emits its ground first and that ground is not the bottom of every board, so an undercroft
    /// appended after it is listed later and stands lower.
    /// </summary>
    [Test]
    public async Task An_undercroft_listed_after_the_ground_it_stands_under_is_still_painted_first()
    {
        // Listed ground-then-undercroft, which is the order a compiled plan emits and the order the document
        // then carries: `deck` stands on `undercroft`, and the document names the upper one first.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 5; x++)
        for (var z = 0; z < 5; z++)
        {
            columns.Add(new ColumnSegment(x, z, 6, 10, "deck"));
            columns.Add(new ColumnSegment(x, z, 1, 6, "undercroft"));
        }
        var terrain = TerrainBuilder.Build(columns);

        var below = TerrainTheme.Default with
        {
            Rim = new BucketSetting(new SolidMaterial(Blocks.Wool, 4)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Wool, 4)),
            Wall = new SolidMaterial(Blocks.Wool, 4),
            Fill = new SolidMaterial(Blocks.Wool, 4),
        };
        var above = TerrainTheme.Default with
        {
            Rim = new BucketSetting(new SolidMaterial(Blocks.Wool, 14)),
            Surface = new BucketSetting(new SolidMaterial(Blocks.Wool, 14)),
            Wall = new SolidMaterial(Blocks.Wool, 14),
            Fill = new SolidMaterial(Blocks.Wool, 14),
        };
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceByLayer,
                             (layer, _, _) => new CellPaint(layer == "undercroft" ? below : above));

        // The undercroft's own courses are its own — not the deck's paint run down through them.
        await Assert.That(terrain.World.GetBlock(2, 3, 2)).IsEqualTo((Blocks.Wool, 4));
        await Assert.That(terrain.World.GetBlock(2, 5, 2)).IsEqualTo((Blocks.Wool, 4));
        // And the deck above still carries its own.
        await Assert.That(terrain.World.GetBlock(2, 7, 2)).IsEqualTo((Blocks.Wool, 14));
        await Assert.That(terrain.World.GetBlock(2, 9, 2)).IsEqualTo((Blocks.Wool, 14));
    }

    /// <summary>
    /// <b>A thing is painted over its own span.</b> A column that starts at a prop layer's own floor is
    /// the thing and nothing beneath it, so its bands run from that floor: no bedrock course, and no fill
    /// reaching down through whatever it stands over.
    /// </summary>
    [Test]
    public async Task A_column_with_its_own_base_carries_no_bedrock_and_no_fill_below_it()
    {
        var ground = TerrainPainter.Resolve(Interior(9) with { Base = 0 }, TerrainTheme.Default);
        await Assert.That(ground[0].Bucket).IsEqualTo(TerrainBucket.Bedrock);
        await Assert.That(ground[0].YFloor).IsEqualTo(0);

        var prop = TerrainPainter.Resolve(Interior(30) with { Base = 24 }, TerrainTheme.Default);
        await Assert.That(prop.Any(band => band.Bucket == TerrainBucket.Bedrock)).IsFalse();
        await Assert.That(prop.Min(band => band.YFloor)).IsEqualTo(24);
        await Assert.That(prop.Max(band => band.YTop)).IsEqualTo(30);
    }

    /// <summary>
    /// <b>A stack read up from a stated world height.</b> The bands are pinned to the world rather than to the
    /// column, so one span carries a run of colours that lands at the same Y in every column it covers —
    /// which is what a layer per colour was paying for.
    /// </summary>
    [Test]
    public async Task A_height_stack_reads_the_same_band_at_the_same_world_y()
    {
        var banded = new BandedMaterial(
            new BandStack([new Band(new SolidMaterial(Blocks.Wool, 14), 2),
                           new Band(new SolidMaterial(Blocks.Wool, 4), 3)], BandEnding.HandOver),
            BandAxis.Height, new SolidMaterial(Blocks.QuartzBlock), From: 20);

        // Two columns whose depth-from-top differs by four still answer the same band at the same Y.
        foreach (var depth in new[] { 0, 4 })
        {
            await Assert.That(banded.Resolve(new BucketContext(0, 20, 0, TerrainBucket.Fill, depth)))
                        .IsEqualTo((Blocks.Wool, 14));
            await Assert.That(banded.Resolve(new BucketContext(0, 22, 0, TerrainBucket.Fill, depth)))
                        .IsEqualTo((Blocks.Wool, 4));
        }
        // Under the stack, and past its last band, the fallback answers.
        await Assert.That(banded.Resolve(new BucketContext(0, 19, 0, TerrainBucket.Fill, 0)))
                    .IsEqualTo((Blocks.QuartzBlock, 0));
        await Assert.That(banded.Resolve(new BucketContext(0, 25, 0, TerrainBucket.Fill, 0)))
                    .IsEqualTo((Blocks.QuartzBlock, 0));
    }

    // ── a height stack that follows the ground ──────────────────────────────────────────────────

    /// <summary>A ramp climbing one block a cell along x, 40 long and 15 deep, and a fill of twelve one-course
    /// bands each its own colour. What a following stack is for: on ground that tilts, a level stack cuts across
    /// the slope, and a following one lays every band parallel to it.</summary>
    private static (BuiltTerrain Terrain, Func<int, int> Top) Ramp()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 40; x++)
        for (var z = 0; z < 15; z++)
            columns.Add(Seg(x, z, 1, 10 + x));
        return (TerrainBuilder.Build(columns), x => 10 + x);
    }

    private static BandedMaterial Beds(int follow, int from) => new(
        new BandStack([.. Enumerable.Range(0, 12).Select(i => new Band(new SolidMaterial(Blocks.Wool, i + 1), 1))]),
        BandAxis.Height, From: from, Follow: follow, Reach: 4);

    /// <summary>The block each column holds <paramref name="depth"/> courses under its surface, across the
    /// middle of the ramp where the window is clear of both ends.</summary>
    private static List<(int Id, int Data)> AtDepth(BandedMaterial beds, int depth)
    {
        var (terrain, top) = Ramp();
        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, TerrainTheme.OfMaterial(beds, TerrainTheme.Default));
        return [.. Enumerable.Range(4, 32).Select(x => terrain.World.GetBlock(x, top(x) - 1 - depth, 7))];
    }

    /// <summary><b>A following stack keeps each band at one depth under the ground.</b> Fully following over
    /// an even grade, the course <c>d</c> blocks down is the same band in every column of the ramp, and each
    /// depth is a different band — the stack is laid along the slope rather than across it.</summary>
    [Test]
    public async Task A_following_height_stack_lays_each_band_at_one_depth_under_a_grade()
    {
        var seen = new List<(int Id, int Data)>();
        for (var depth = 0; depth < 9; depth++)
        {
            var row = AtDepth(Beds(follow: 100, from: -12), depth).Distinct().ToList();
            await Assert.That((depth, row.Count)).IsEqualTo((depth, 1));
            seen.Add(row[0]);
        }
        await Assert.That(seen.Distinct().Count()).IsEqualTo(9);
    }

    /// <summary>The same stack left level cuts across the slope: a course at one depth under the ramp crosses a
    /// new band with every block the ground climbs.</summary>
    [Test]
    public async Task A_level_height_stack_cuts_across_a_grade()
    {
        // Two courses down the ramp runs y 11..42, so a level stack starting at y 11 meets every band on it.
        var row = AtDepth(Beds(follow: 0, from: 11), depth: 2);
        await Assert.That(row.Distinct().Count()).IsGreaterThan(1);
    }

    /// <summary>With no ground to follow — a swatch, a house course — a following stack reads world Y exactly as
    /// the same stack left level does, rather than lifting its bands by nothing in particular.</summary>
    [Test]
    public async Task A_following_stack_with_no_ground_reads_world_height()
    {
        var following = Beds(follow: 100, from: 3);
        var level = Beds(follow: 0, from: 3);
        for (var y = 0; y < 20; y++)
            await Assert.That(following.Resolve(new BucketContext(5, y, 5, TerrainBucket.Fill, 0)))
                        .IsEqualTo(level.Resolve(new BucketContext(5, y, 5, TerrainBucket.Fill, 0)));
    }

    /// <summary><b>A dip adds to the ground a stack follows.</b> Fully following a ramp that climbs one block a
    /// column, with a dip of −1 east, the datum is the ground less the climb: the same bands a level stack
    /// starting at the ground's height at the origin lays, in every column the window is clear of the ends.</summary>
    [Test]
    public async Task A_dip_adds_to_the_ground_a_following_stack_reads()
    {
        var dipped = Beds(follow: 100, from: -12) with { Dip = new BedDip(-1, 0) };
        for (var depth = 0; depth < 9; depth++)
        {
            var row = AtDepth(dipped, depth);
            var level = AtDepth(Beds(follow: 0, from: -12 + 10), depth);
            await Assert.That(row.Zip(level).Count(pair => pair.First != pair.Second)).IsLessThanOrEqualTo(2);
        }
    }

    // ── the angle mask ──────────────────────────────────────────────────────────────────────────

    /// <summary>A board 27 wide: a level field at x 0..8, a ramp climbing one block a cell at x 9..17, and a
    /// level shelf at x 18..26. The two cases the mask exists to tell apart, neither of which any other column
    /// fact distinguishes. Wide enough that the middle of each stretch is clear of the window either side.</summary>
    private static BuiltTerrain Hillside()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 27; x++)
        for (var z = 0; z < 15; z++)
            columns.Add(Seg(x, z, 1, 10 + Math.Clamp(x - 8, 0, 9)));
        return TerrainBuilder.Build(columns);
    }

    /// <summary>A staircase falling one block every <paramref name="tread"/> cells across a 33-wide board —
    /// what a gentle grade actually is on ground quantised to whole blocks, and the shape a one-cell window
    /// misreads.</summary>
    private static BuiltTerrain Staircase(int tread)
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 33; x++)
        for (var z = 0; z < 15; z++)
            columns.Add(Seg(x, z, 1, 10 + x / tread));
        return TerrainBuilder.Build(columns);
    }

    private static ColumnProfile Interior(int top, int slope) =>
        new(top, VoidEdge: false, OpenEdge: false, ClosedEdge: false, VoidDrop: -1, TerrainDrop: -1, Slope: slope);

    [Test]
    public async Task A_surface_that_thins_with_the_slope_lies_three_deep_on_level_ground_and_none_on_a_cliff()
    {
        var theme = TerrainTheme.Default with { Surface = TerrainTheme.Default.Surface with { Depth = 1, Soil = SoilDepth.Thinning } };
        int Courses(int slope) => TerrainPainter.Resolve(Interior(40, slope), theme)
            .Where(band => band.Bucket == TerrainBucket.Surface).Sum(band => band.YTop - band.YFloor);

        await Assert.That(Courses(0)).IsEqualTo(3);
        await Assert.That(Courses(24)).IsEqualTo(3);
        await Assert.That(Courses(25)).IsEqualTo(2);
        await Assert.That(Courses(40)).IsEqualTo(1);
        await Assert.That(Courses(55)).IsEqualTo(0).Because("steeper than every entry, the rock shows");
        await Assert.That(TerrainPainter.Resolve(Interior(40, 70), theme)[^1].Bucket).IsEqualTo(TerrainBucket.Fill);
        await Assert.That(TerrainPainter.Resolve(Interior(40, 70), TerrainTheme.Default)[^1].Bucket)
            .IsEqualTo(TerrainBucket.Surface).Because("a surface that states no soil keeps its depth at any slope");
    }

    [Test]
    public async Task A_tread_beside_a_step_reads_as_a_ledge_and_a_ramp_keeps_its_angle()
    {
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 21; x++)
        for (var z = 0; z < 15; z++)
            columns.Add(Seg(x, z, 1, x < 10 ? 10 : 14));
        var terrain = TerrainBuilder.Build(columns);
        var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop);

        foreach (var cell in new[] { (9, 7), (10, 7), (11, 7) })
        {
            await Assert.That(profile.TryGetColumn(cell, out var tread)).IsTrue();
            await Assert.That((cell, tread.Slope)).IsEqualTo((cell, TerrainProfile.LedgeTread))
                .Because("three of its four neighbours stand level with it");
        }
        var ramp = new TerrainProfile(Hillside().World, Hillside().SurfaceTop);
        await Assert.That(ramp.TryGetColumn((13, 7), out var climbing)).IsTrue();
        await Assert.That(climbing.Slope).IsEqualTo(45);
    }

    [Test]
    public async Task A_surfaces_soil_survives_the_theme_json_and_the_library_decomposition()
    {
        var theme = TerrainTheme.Default with { Surface = TerrainTheme.Default.Surface with { Soil = SoilDepth.Thinning } };

        await Assert.That(TerrainThemeJson.Deserialize(TerrainThemeJson.Serialize(theme))).IsEqualTo(theme);
        await Assert.That(TerrainThemeComposer.Compose(TerrainThemeComposer.Decompose(theme))).IsEqualTo(theme);
        await Assert.That(TerrainThemeJson.Serialize(theme)).Contains("\"below\":25");
    }

    [Test]
    public async Task A_ramp_climbing_one_block_a_cell_reads_forty_five_degrees_and_a_field_reads_nought()
    {
        var terrain = Hillside();
        var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop);

        // Well inside the level field, and well inside the level shelf: no inclination at all.
        foreach (var cell in new[] { (3, 7), (23, 7) })
        {
            await Assert.That(profile.TryGetColumn(cell, out var flat)).IsTrue();
            await Assert.That((cell, flat.Slope)).IsEqualTo((cell, 0));
        }

        // The middle of the ramp, where every neighbour in x is one block from the last.
        await Assert.That(profile.TryGetColumn((13, 7), out var ramp)).IsTrue();
        await Assert.That(ramp.Slope).IsEqualTo(45);
    }

    /// <summary><b>A sustained slope reads the same angle at every window</b>, which is what makes widening the
    /// window free: it costs a real slope nothing and only suppresses the isolated step. One block every four
    /// cells is 14 degrees whether it is read one cell either side or four.</summary>
    [Test]
    public async Task A_grade_reads_its_own_angle_whatever_the_window()
    {
        foreach (var window in new[] { 1, 2, 3, 4 })
        {
            var terrain = Staircase(tread: 4);
            var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop, slopeWindow: window);
            // Averaged over the middle of the board, away from its edges, the grade is 14 degrees.
            var read = new List<int>();
            for (var x = 8; x < 25; x++)
            {
                await Assert.That(profile.TryGetColumn((x, 7), out var cell)).IsTrue();
                read.Add(cell.Slope);
            }
            // Within a degree: the per-cell answer is a whole number, and a window that does not divide the
            // tread evenly alternates between the two it rounds to.
            await Assert.That((window, Math.Abs(read.Average() - 14) <= 1)).IsEqualTo((window, true));
        }
    }

    /// <summary><b>The window is what stops a gentle grade being painted as a flight of steps.</b> Read one
    /// cell either side, a staircase is 27 degrees on each riser and nothing on each tread, so a mask cutting
    /// anywhere between those two speckles the slope. Read two cells either side, every cell of it answers the
    /// grade.</summary>
    [Test]
    public async Task A_one_cell_window_reads_the_stair_and_a_two_cell_window_reads_the_grade()
    {
        var terrain = Staircase(tread: 4);
        int[] Read(int window)
        {
            var profile = new TerrainProfile(terrain.World, terrain.SurfaceTop, slopeWindow: window);
            var read = new List<int>();
            for (var x = 8; x < 25; x++) { profile.TryGetColumn((x, 7), out var cell); read.Add(cell.Slope); }
            return [.. read];
        }

        // One cell: the readings split into two populations, a riser one and a tread one.
        var narrow = Read(1);
        await Assert.That(narrow.Distinct().Order()).IsEquivalentTo(new[] { 0, 27 });

        // Two cells: nothing reads above 20, so a mask cutting there paints the whole grade one material.
        var wide = Read(2);
        await Assert.That(wide.Max()).IsLessThan(20);
    }

    /// <summary>What the window costs, stated as the number that bounds it: a face softens as the window
    /// widens, because the drop is spread over more cells. At two it is still unmistakably a face.</summary>
    [Test]
    public async Task A_face_stays_a_face_at_the_window_the_profile_reads_at()
    {
        // A six-block drop across the middle of an otherwise level board.
        var columns = new List<ColumnSegment>();
        for (var x = 0; x < 25; x++)
        for (var z = 0; z < 15; z++)
            columns.Add(Seg(x, z, 1, x < 12 ? 16 : 10));
        var terrain = TerrainBuilder.Build(columns);

        foreach (var (window, expected) in new[] { (1, 72), (2, 56), (3, 45) })
            await Assert.That((window, SurfaceGradient.Degrees(terrain.SurfaceTop, 11, 7, window))).IsEqualTo((window, expected));

        // The paint reads the lip as the ledge it is: three of its four neighbours stand level with it, so the
        // top of the face keeps its turf and the face itself is the wall under it.
        var painted = new TerrainProfile(terrain.World, terrain.SurfaceTop);
        await Assert.That(painted.TryGetColumn((11, 7), out var lip)).IsTrue();
        await Assert.That(lip.Slope).IsEqualTo(TerrainProfile.LedgeTread);
    }

    [Test]
    public async Task The_void_is_not_a_slope()
    {
        // The board's own border falls five blocks to nothing on one side. A coastline is level ground that
        // stops, so a neighbour off the footprint is read as level with the cell itself and the border of the
        // level field answers nought — the same as its middle.
        var profile = new TerrainProfile(Hillside().World, Hillside().SurfaceTop);
        await Assert.That(profile.TryGetColumn((0, 7), out var border)).IsTrue();
        await Assert.That(border.Slope).IsEqualTo(0);
    }

    [Test]
    public async Task A_slope_stack_finishes_the_face_of_a_hill_differently_from_its_meadow()
    {
        // The angle mask: grass to 19 degrees, coarse dirt to 34, bare stone above. The wall bucket cannot
        // draw this — a 45-degree ramp has no exposed riser, so every cell here is surface.
        var terrain = Hillside();
        var mask = new BandedMaterial(
            new BandStack([new Band(new SolidMaterial(Blocks.Grass), 20),
                           new Band(new SolidMaterial(Blocks.Dirt, 1), 25),
                           new Band(new SolidMaterial(Blocks.Cobblestone), 45)]),
            BandAxis.Slope);
        var theme = TerrainTheme.Default with { Surface = new BucketSetting(mask), Rim = new BucketSetting(mask) };

        TerrainPainter.Paint(terrain.World, terrain.Record, terrain.SurfaceTop, theme);

        // Field and shelf: meadow. Ramp: bare rock.
        await Assert.That(terrain.World.GetBlock(3, 9, 7).Id).IsEqualTo(Blocks.Grass);
        await Assert.That(terrain.World.GetBlock(23, 18, 7).Id).IsEqualTo(Blocks.Grass);
        await Assert.That(terrain.World.GetBlock(13, 14, 7).Id).IsEqualTo(Blocks.Cobblestone);
    }

    /// <summary>A ground-layer segment, for a test whose subject is the fill rather than the stack.</summary>
    private static ColumnSegment Seg(int x, int z, int floor, int top) => new(x, z, floor, top, "ground");
}
