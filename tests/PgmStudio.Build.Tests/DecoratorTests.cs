using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The dressing pass: the third walk over a realized world, adding the
/// terrain's life on top of the paint. The cases that matter are the ones a preview cannot show — that a prop
/// lands where it was placed and nowhere else, that a path repaints rather than builds, that the paint
/// underneath really gates flora, that protected ground is really left alone, and above all that a prop lands
/// identically for every team.
/// </summary>
public sealed class DecoratorTests
{
    /// <summary>A flat painted plateau: <paramref name="size"/> square of grass over stone, its first air
    /// course at y = 8 — the same shape the painter hands the pass in a real export.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Plateau(
        int size = 40, int surfaceBlock = Blocks.Grass, int from = 0)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = from; z < from + size; z++)
        for (var x = from; x < from + size; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 7, z, surfaceBlock);
            top[(x, z)] = 8;
        }
        return (world, top);
    }

    private static DressingContext Context(
        Dictionary<(int X, int Z), int> top, IReadOnlyList<PlacedProp> props,
        Func<int, int, KeepOut?>? keptClear = null, string? symmetry = null, double centerX = 0, double centerZ = 0,
        Func<int, int, bool>? goalClearance = null, (string Word, Columns Ground)? region = null)
        => new(top, props, keptClear ?? ((_, _) => null), new Fold(symmetry, centerX, centerZ),
               IsGoalClearance: goalClearance,
               Regions: region is { } drawn ? new Dictionary<string, Columns> { [drawn.Word] = drawn.Ground } : null);

    /// <summary><b>A stroke is turned away by ground somebody drew, and by nothing else.</b> The keep-out mask
    /// is about things that <em>stand</em> on ground; a stroke stands on nothing, replaces one course of
    /// finish, and in front of a door it IS the lane the approach is being kept clear for. Held to the whole
    /// mask a road stops short of every spawn and tapers away as the approach rect crosses it.</summary>
    [Test]
    public async Task A_stroke_paves_through_a_door_approach_and_stops_at_a_drawn_structure()
    {
        var (world, top) = Plateau();
        // The mask a spawn at the far end of the plateau builds: its own margin over z 30+, the lane in
        // front of its door over z 24..29, and a drawn thing — a wall, a stair, a crop bed — at x 30.
        static KeepOut? Mask(int x, int z) =>
            x is >= 29 and <= 31 ? KeepOut.Structure
            : z >= 30 ? KeepOut.Spawn
            : z >= 24 ? KeepOut.Approach
            : null;

        var tally = Decorator.Decorate(world, Context(top,
        [
            new StrokeProp
            {
                Id = "lane", Points = [[20, 4], [20, 34]], Radius = 2, Seed = 5, ClaimsGround = true,
                Pave = new SolidMaterial(Blocks.Gravel),
            },
            new StrokeProp
            {
                Id = "cross", Points = [[4, 12], [36, 12]], Radius = 2, Seed = 5, ClaimsGround = true,
                Pave = new SolidMaterial(Blocks.Gravel),
            },
        ], keptClear: Mask));

        await Assert.That(tally.Declines).IsEmpty();
        // Through the approach and on into the spawn's own margin: a road that stops in front of a door
        // leads nowhere, and neither reason is about a block standing on the ground.
        await Assert.That(world.GetBlock(20, 7, 26).Id).IsEqualTo(Blocks.Gravel);
        await Assert.That(world.GetBlock(20, 7, 32).Id).IsEqualTo(Blocks.Gravel);
        // And stopped dead at the drawn structure, which is the one thing `keepClear` exists to protect:
        // the crossing road paves either side of x 30 and not on it.
        await Assert.That(world.GetBlock(27, 7, 12).Id).IsEqualTo(Blocks.Gravel);
        await Assert.That(world.GetBlock(30, 7, 12).Id).IsNotEqualTo(Blocks.Gravel);
        await Assert.That(world.GetBlock(34, 7, 12).Id).IsEqualTo(Blocks.Gravel);
    }

    /// <summary>A goal's clearance over the square [16,24]² — the shape `DressingScope.GoalClearanceAt`
    /// derives from a goal at (20, 20), stated here as the literal it is so these tests read the pass rather
    /// than the derivation.</summary>
    private static bool ClearanceAt20(int x, int z) => x is >= 16 and <= 24 && z is >= 16 and <= 24;

    private static (string Word, Columns Ground) GoalAt20 => (PlayRegions.Goal, Columns.Of([new Column(20, 20)]));

    private static (string Word, Columns Ground) Kept(Func<int, int, bool> holds) =>
        (PlayRegions.KeptClear, Columns.Of(AreaCells(40).Where(cell => holds(cell.X, cell.Z)).Select(cell => (Column)cell)));

    private static IEnumerable<(int X, int Z)> AreaCells(int size) =>
        Enumerable.Range(0, size).SelectMany(x => Enumerable.Range(0, size).Select(z => (x, z)));

    private static IEnumerable<(int X, int Y, int Z, int Id, int Data)> Placed(
        VoxelWorld world, IEnumerable<(int X, int Z)> cells, int fromY, int toY)
    {
        foreach (var (x, z) in cells)
        for (var y = fromY; y <= toY; y++)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id != Blocks.Air) yield return (x, y, z, id, data);
        }
    }

    // A square area covering the whole plateau — what "grow cover here" looks like when the case under test is
    // about something other than where the area's edge falls.
    private static double[][] AreaOver(int size) => [[0, 0], [size - 1, 0], [size - 1, size - 1], [0, size - 1]];

    // ── nothing by default ─────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task An_undressed_map_is_left_exactly_as_the_painter_left_it()
    {
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top, []));

        await Assert.That(placed).IsEqualTo(new DressingPlacement());
        await Assert.That(Placed(world, top.Keys, 8, 40)).IsEmpty();
    }

    // ── every whole-prop decline is reported with its reason ───────────────────────────────────────
    [Test]
    public async Task A_house_stands_over_the_stroke_and_the_paving_still_keeps_a_tree_off_it()
    {
        // The path is laid first and a road is meant to run to a porch or a door, so a house at the END of
        // the pavement wins the ground and the path simply ends at its wall (a house the road carries on past
        // is DR-CROSS, below). The band's claim still holds against the props above the buildings: a trunk in
        // the middle of the route is refused, with the colliding cell named.
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
        [
            new StrokeProp
            {
                Id = "p", Points = [[16, 20], [35, 20]], Radius = 2, Seed = 5, ClaimsGround = true,
                Pave = new SolidMaterial(Blocks.Gravel),
            },
            new HouseProp
            {
                Id = "h", Wings = [new AuthoredWing([[12, 16], [20, 24]])],
                Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
            },
            new TreeProp { Id = "t", X = 30, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } },
        ]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(tally.Trees).IsEqualTo(0);
        var drop = tally.Declines.Single(d => d.SubjectIds.Contains("t"));
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.GroundTaken);
        // Neither a refusal nor a remark: the world is built and this tree is not in it, which is the one
        // thing a caller reading the 2xx cannot learn any other way.
        await Assert.That(drop.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(drop.Message).Contains("treeOffPaving fails tree:t#0");
        await Assert.That(drop.Message).Contains("0 columns from stroke:p#0 at (30, 20), at least 1");
        // The road survives up to the wall and the house's floor owns the ground inside it.
        await Assert.That(world.GetBlock(25, 7, 20).Id).IsEqualTo(Blocks.Gravel);
        await Assert.That(world.GetBlock(6, 7, 20).Id).IsNotEqualTo(Blocks.Gravel);
    }

    [Test]
    public async Task A_route_is_its_line_end_to_end_and_the_record_gives_it_only_the_courses_it_still_paves()
    {
        // The same road ending at a house: the courses under the house are the house's, so the stroke owns only
        // what carries its gravel when the pass ends.
        var (world, top) = Plateau();
        var record = new WorldProvenance();
        var tally = Decorator.Decorate(world, Context(top,
        [
            new StrokeProp
            {
                Id = "p", Points = [[16, 20], [35, 20]], Radius = 2, Seed = 5, ClaimsGround = true,
                Pave = new SolidMaterial(Blocks.Gravel),
            },
            new HouseProp
            {
                Id = "h", Wings = [new AuthoredWing([[12, 16], [20, 24]])],
                Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
            },
        ]), record);

        var road = record.PiecesLaying(StampParts.Paving).Single();
        await Assert.That(road.Id).IsEqualTo(new PieceId(PieceKinds.Stroke, "p", 0));
        var line = road.Shape!.Centreline();
        await Assert.That((line[0], line[^1])).IsEqualTo(((16, 20), (35, 20)));
        var paved = record.BlocksOf(road.Id);
        await Assert.That(paved).IsNotEmpty();
        await Assert.That(paved.All(column => world.GetBlock(column.Key.X, column.Value.Highest, column.Key.Z).Id == Blocks.Gravel)).IsTrue();
        await Assert.That(paved.Keys.Any(cell => cell.X <= 20)).IsFalse();
    }

    [Test]
    public async Task A_house_the_road_runs_past_is_declined_and_paint_is_not_a_road()
    {
        // The same road and a house in the middle of it: what was one way through the board becomes two dead
        // ends facing a wall, so the whole building is declined (DR-CROSS). The stroke has to be a route — a
        // band laid to change a finish is ground rather than a way, and a house on paint is a house on grass.
        HouseProp Middle() => new()
        {
            Id = "h", Wings = [new AuthoredWing([[14, 16], [22, 24]])],
            Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
        };
        StrokeProp Band(bool route) => new()
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Seed = 5, ClaimsGround = route,
            Pave = new SolidMaterial(Blocks.Gravel),
        };

        var (paved, pavedTop) = Plateau();
        var across = Decorator.Decorate(paved, Context(pavedTop, [Band(route: true), Middle()]));

        await Assert.That(across.Houses).IsEqualTo(0);
        var drop = across.Declines.Single(finding => finding.SubjectIds.Contains("h"));
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.RouteCrossed);
        await Assert.That(drop.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(drop.Message).Contains("overlaps road 'p'");

        var (painted, paintedTop) = Plateau();
        var overPaint = Decorator.Decorate(painted, Context(paintedTop, [Band(route: false), Middle()]));

        await Assert.That(overPaint.Houses).IsEqualTo(1);
        await Assert.That(overPaint.Declines).IsEmpty();
    }

    [Test]
    public async Task Paint_is_planted_over_and_only_a_route_is_kept_clear_of()
    {
        // The standoff exists to stop a canopy closing over a road. A stroke that is a grass tongue over a
        // crag is ground rather than a way through, and asking the same distance of it is what leaves a board
        // with nothing plantable: the same geometry, the same brush, one word apart.
        StrokeProp Band(bool route) => new()
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Seed = 5, ClaimsGround = route,
            Pave = new SolidMaterial(Blocks.Gravel),
        };

        var (painted, paintedTop) = Plateau();
        var overPaint = Decorator.Decorate(painted, Context(paintedTop,
            [Band(route: false), new TreeProp { Id = "t", X = 20, Z = 23, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }]));
        await Assert.That(overPaint.Trees).IsEqualTo(1);
        await Assert.That(overPaint.Declines).IsEmpty();

        var (paved, pavedTop) = Plateau();
        var overRoute = Decorator.Decorate(paved, Context(pavedTop,
            [Band(route: true), new TreeProp { Id = "t", X = 20, Z = 23, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }]));
        await Assert.That(overRoute.Trees).IsEqualTo(0);
        await Assert.That(overRoute.Declines.Single(d => d.SubjectIds.Contains("t")).Rule)
            .IsEqualTo(DressingRules.RoadStandoff);

        // Both lay the same ground: paint is not a weaker road, it is the same band without the claim.
        await Assert.That(overPaint.PathCells).IsEqualTo(overRoute.PathCells);
    }

    [Test]
    public async Task A_trunk_keeps_three_blocks_off_the_road_and_a_rock_rests_only_its_edge_on_it()
    {
        // The author's ruling: a road may pass a forest, but a trunk against the kerb reads as trees in the
        // road. The path here paves z 18–21 (radius 2 on the z=20 line), so a trunk at z=23 stands two blocks
        // off the pavement — inside a tree's three-block standoff — and one at z=25 keeps it. A rock keeps no
        // distance and may set the outer ring of its footprint on the road, one block deep: one whose edge
        // overlaps the kerb seats, one standing in the middle of the road is refused.
        StrokeProp Road() => new()
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Seed = 5, ClaimsGround = true,
            Pave = new SolidMaterial(Blocks.Gravel),
        };

        var (near, nearTop) = Plateau();
        var refused = Decorator.Decorate(near, Context(nearTop,
            [Road(), new TreeProp { Id = "t", X = 20, Z = 23, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }]));
        await Assert.That(refused.Trees).IsEqualTo(0);
        var drop = refused.Declines.Single(d => d.SubjectIds.Contains("t"));
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.RoadStandoff);
        await Assert.That(drop.Message).Contains("2 columns from stroke:p#0 at (");
        // The decline states the move that clears the standoff: the tree's own anchor carried away from the
        // road, on the layout's props by the tree's id, to a cell three or more off the pavement's z 18–21.
        var edit = drop.Edit;
        await Assert.That(edit).IsNotNull();
        await Assert.That(edit!.Document).IsEqualTo("layout");
        await Assert.That(edit.Path).IsEqualTo("dressing.props[t]");
        await Assert.That(edit.Op).IsEqualTo("move");
        await Assert.That(edit.Value.GetProperty("x").GetInt32()).IsEqualTo(20);
        await Assert.That(edit.Value.GetProperty("z").GetInt32()).IsGreaterThanOrEqualTo(24);

        var (clear, clearTop) = Plateau();
        var seated = Decorator.Decorate(clear, Context(clearTop,
            [Road(), new TreeProp { Id = "t", X = 20, Z = 25, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }]));
        await Assert.That(seated.Trees).IsEqualTo(1);
        await Assert.That(seated.Declines).IsEmpty();

        var (rocky, rockyTop) = Plateau();
        var rocks = Decorator.Decorate(rocky, Context(rockyTop,
        [
            Road(),
            new BoulderProp { Id = "b-edge", X = 10, Z = 23, Seed = 3, Style = new BoulderStyle { Size = 1, Mossy = false } },
            new BoulderProp { Id = "b-middle", X = 28, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 3, Mossy = false } },
        ]));
        await Assert.That(rocks.Boulders).IsEqualTo(1);
        var refusedRock = rocks.Declines.Single();
        await Assert.That(refusedRock.SubjectIds).IsEquivalentTo(new[] { "b-middle" });
        await Assert.That(refusedRock.Rule).IsEqualTo(DressingRules.RoadStandoff);
        // The seated rock really is over the kerb: a cell of it stands on the pavement's last row, z 21.
        await Assert.That(rocks.Placements.Any(claim => claim.Piece.Unit == "b-edge" && claim.Cells.Any(cell => cell.Z == 21)))
            .IsTrue();
    }

    [Test]
    public async Task A_tree_over_the_void_is_reported_dropped_and_a_seated_one_reports_nothing()
    {
        // One tree on the plateau, one clicked past its edge: the seated one stands, the void one is a
        // reported decline rather than a silently smaller count — and a board with no drops answers null.
        var (world, top) = Plateau();
        var seated = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t-on", X = 14, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 16 } }]));
        await Assert.That(seated.Trees).IsEqualTo(1);
        await Assert.That(seated.Declines).IsEmpty();

        var (world2, top2) = Plateau();
        var dropped = Decorator.Decorate(world2, Context(top2,
            [new TreeProp { Id = "t-off", X = 200, Z = 200, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 16 } }]));
        await Assert.That(dropped.Trees).IsEqualTo(0);
        var drop = dropped.Declines.Single(d => d.SubjectIds.Contains("t-off"));
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.NoGround);
        await Assert.That(drop.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(drop.Message).Contains("tree 't-off' has no ground at (");
    }

    /// <summary>A hand-built tree carried as its own blocks: three logs up, a stair laid across the top climbing
    /// east, and two leaves — one saved with the game's check bit on. It stands where it was clicked with its
    /// foot on the ground, every leaf comes out no-decay, and its <c>rot_90</c> image turns the stair with the
    /// body rather than leaving it climbing east.</summary>
    private static TreeStyle Copied() => new()
    {
        Form = TreeForm.Copied,
        Body = [[0, 0, 0, Blocks.Log, 12], [0, 1, 0, Blocks.Log, 12], [0, 2, 0, Blocks.Log, 12],
                [1, 3, 0, 164, Blocks.StairEast], [0, 3, 0, Blocks.Leaves, 8], [-1, 3, 0, Blocks.Leaves, 0]],
    };

    [Test]
    public async Task A_copied_tree_stands_block_for_block_with_its_leaves_kept_and_its_stairs_turned()
    {
        var (world, top) = Plateau(size: 60);
        var placed = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "cut", X = 20, Z = 20, Seed = 5, Style = Copied() }],
            symmetry: "rot_90", centerX: 30, centerZ: 30));
        await Assert.That(placed.Trees).IsEqualTo(4);
        await Assert.That(placed.Declines).IsEmpty();

        // The original: foot on the first air course, the stair climbing east, both leaves no-decay.
        await Assert.That(world.GetBlock(20, 8, 20)).IsEqualTo((Blocks.Log, 12));
        await Assert.That(world.GetBlock(20, 10, 20)).IsEqualTo((Blocks.Log, 12));
        await Assert.That(world.GetBlock(21, 11, 20)).IsEqualTo((164, Blocks.StairEast));
        await Assert.That(world.GetBlock(20, 11, 20)).IsEqualTo((Blocks.Leaves, DressingPalette.LeafNoDecay));
        await Assert.That(world.GetBlock(19, 11, 20)).IsEqualTo((Blocks.Leaves, DressingPalette.LeafNoDecay));

        // Its quarter-turned image about (30, 30): the anchor lands at (39, 20) and the stair, which stood a
        // block east of the trunk, stands a block along the turned axis — climbing that way, not east.
        var image = Enumerable.Range(0, 60).SelectMany(x => Enumerable.Range(0, 60).Select(z => (x, z)))
            .Where(c => c != (20, 20) && world.GetBlock(c.x, 8, c.z).Id == Blocks.Log).ToList();
        await Assert.That(image.Count).IsEqualTo(3);
        foreach (var (ax, az) in image)
        {
            var stair = new[] { (ax + 1, az), (ax - 1, az), (ax, az + 1), (ax, az - 1) }
                .Single(c => world.GetBlock(c.Item1, 11, c.Item2).Id == 164);
            var facing = world.GetBlock(stair.Item1, 11, stair.Item2).Data & 3;
            var expected = stair.Item1 > ax ? Blocks.StairEast : stair.Item1 < ax ? Blocks.StairWest
                : stair.Item2 > az ? Blocks.StairSouth : Blocks.StairNorth;
            await Assert.That(facing).IsEqualTo(expected);
        }
    }

    /// <summary>A schematic's own turn swings its body clockwise about its anchor, the stair inside it facing the
    /// turned way, before any image's turn is applied.</summary>
    [Test]
    public async Task A_schematic_turned_a_quarter_stands_turned_clockwise_with_its_blocks()
    {
        var (world, top) = Plateau(size: 60, surfaceBlock: Blocks.Stone);
        var cart = new SchematicStyle { Body = [[0, 0, 0, 5, 0], [1, 0, 0, 5, 0], [1, 1, 0, 164, Blocks.StairEast]] };
        var placed = Decorator.Decorate(world, Context(top,
            [new SchematicProp { Id = "cart", X = 20, Z = 20, StyleKey = "cart", Style = cart, Turn = 90 }]));

        await Assert.That(placed.Declines).IsEmpty();
        await Assert.That(world.GetBlock(20, 8, 21)).IsEqualTo((5, 0));
        await Assert.That(world.GetBlock(21, 8, 20).Id).IsNotEqualTo(5);
        await Assert.That(world.GetBlock(20, 9, 21)).IsEqualTo((164, Blocks.StairSouth));
    }

    /// <summary>A schematic is stamped block for block, turned with its image, on any ground — stone asks no
    /// rooting of it — and its builder is reported for the schematics, never for the trees.</summary>
    [Test]
    public async Task A_schematic_stands_block_for_block_on_any_ground_and_credits_its_builder()
    {
        var (world, top) = Plateau(size: 60, surfaceBlock: Blocks.Stone);
        var cart = new SchematicStyle
        {
            Body = [[0, 0, 0, 5, 0], [1, 0, 0, 5, 0], [1, 1, 0, 164, Blocks.StairEast], [0, 1, 0, Blocks.Leaves, 8]],
            Builder = "rockymine",
        };
        var placed = Decorator.Decorate(world, Context(top,
            [new SchematicProp { Id = "cart", X = 20, Z = 20, Seed = 5, StyleKey = "cart", Style = cart }],
            symmetry: "rot_90", centerX: 30, centerZ: 30));

        await Assert.That(placed.Schematics).IsEqualTo(4);
        await Assert.That(placed.Trees).IsEqualTo(0);
        await Assert.That(placed.Declines).IsEmpty();
        await Assert.That(world.GetBlock(20, 8, 20)).IsEqualTo((5, 0));
        await Assert.That(world.GetBlock(21, 9, 20)).IsEqualTo((164, Blocks.StairEast));
        await Assert.That(world.GetBlock(20, 9, 20)).IsEqualTo((Blocks.Leaves, DressingPalette.LeafNoDecay));
        await Assert.That(placed.SchematicBuilders).IsEquivalentTo(["rockymine"]);
        await Assert.That(placed.TreeBuilders).IsEmpty();
        await Assert.That(placed.Placements.Count(claim => claim.Piece.Kind == PieceKinds.Schematic)).IsEqualTo(4);
    }

    /// <summary>A copied tree's builder is reported once the tree stands — once for every tree of theirs, and
    /// never for a tree declined everywhere, which is not in the map to be credited for.</summary>
    [Test]
    public async Task The_builders_of_the_copied_trees_that_stand_are_reported_once_each()
    {
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top,
        [
            new TreeProp { Id = "a", X = 10, Z = 10, Seed = 5, Style = Copied() with { Builder = "rockymine" } },
            new TreeProp { Id = "b", X = 30, Z = 30, Seed = 5, Style = Copied() with { Builder = "Rockymine" } },
            new TreeProp { Id = "off", X = 200, Z = 200, Seed = 5, Style = Copied() with { Builder = "elsewhere" } },
            new TreeProp { Id = "c", X = 10, Z = 30, Seed = 5, Style = Copied() },
            new TreeProp { Id = "t", X = 30, Z = 10, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } },
        ]));
        await Assert.That(placed.Trees).IsEqualTo(4);
        await Assert.That(placed.TreeBuilders).IsEquivalentTo(["rockymine"]);

        var (bare, bareTop) = Plateau();
        var none = Decorator.Decorate(bare, Context(bareTop, [new TreeProp { Id = "c", X = 10, Z = 10, Seed = 5, Style = Copied() }]));
        await Assert.That(none.Builders).IsNull();
    }

    // ── a prop stands where it was placed ──────────────────────────────────────────────────────────
    [Test]
    public async Task A_tree_grows_where_it_was_placed_and_nowhere_else()
    {
        // The whole point of the rework: dressing is authored, so a tree is at (14, 20) because someone put it
        // there. Nothing anywhere else on a forty-block plateau.
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t", X = 14, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 16 } }]));

        await Assert.That(tally.Trees).IsEqualTo(1);
        var logs = Placed(world, top.Keys, 8, 40).Where(b => b.Id == Blocks.Log).ToList();
        await Assert.That(logs).IsNotEmpty();
        await Assert.That(logs.Min(b => b.Y)).IsEqualTo(8);                  // seated on the surface, not sunk
        // and standing at its own cell: limbs reach out, but the whole tree is within a crown's radius of
        // where it was put, not somewhere else on a forty-block plateau.
        await Assert.That(logs.Max(b => Math.Abs(b.X - 14))).IsLessThan(9);
        await Assert.That(logs.Max(b => Math.Abs(b.Z - 20))).IsLessThan(9);
    }

    // ── the measured crown radius the point-and-radius foliage render reads ───────────────────────────
    [Test]
    [Arguments("oak", 16.0)]
    [Arguments("spruce", 20.0)]
    [Arguments("birch", 18.0)]
    public async Task Canopy_radius_never_falls_short_of_the_crown_the_tree_actually_builds(
        string species, double height)
    {
        // Decorator.CanopyRadius is read before any world exists — a caller placing the point-and-radius render
        // has no build to measure. This is the check that the number it answers with is honest: no real leaf
        // block, in the tree the same prop actually stamps, stands further from the trunk than it claims.
        var tree = new TreeProp { Id = "t", X = 20, Z = 20, Seed = 7, Style = new TreeStyle { Species = species, Height = height } };
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [tree]));

        var radius = Decorator.CanopyRadius(tree);
        var leaves = Placed(world, top.Keys, 8, 40).Where(b => b.Id is Blocks.Leaves or Blocks.Leaves2).ToList();

        await Assert.That(leaves).IsNotEmpty();
        await Assert.That(radius).IsGreaterThan(0);
        foreach (var leaf in leaves)
        {
            var reach = Math.Sqrt(Math.Pow(leaf.X - tree.X, 2) + Math.Pow(leaf.Z - tree.Z, 2));
            await Assert.That(reach).IsLessThanOrEqualTo(radius);
        }
    }

    [Test]
    public async Task Canopy_radius_covers_a_copied_trees_own_leaves()
    {
        // The other arm of the same switch: a copied tree's reach is read off the blocks it carries rather
        // than off a species' proportions, and the render placing a point and a radius has only this number.
        var tree = new TreeProp { Id = "cut", X = 20, Z = 20, Seed = 5, Style = Copied() };
        var radius = Decorator.CanopyRadius(tree);

        var leaves = tree.Style.BodyCells.Where(cell => cell.Id is Blocks.Leaves or Blocks.Leaves2).ToList();
        await Assert.That(leaves).IsNotEmpty();
        foreach (var leaf in leaves)
            await Assert.That(Math.Sqrt((double)leaf.X * leaf.X + (double)leaf.Z * leaf.Z))
                .IsLessThanOrEqualTo(radius);
    }

    [Test]
    public async Task A_taller_tree_of_the_same_species_reads_a_larger_canopy_radius()
    {
        // The measured figure tracks what the tree is actually asked to be, which a species-nominal constant
        // could not — the same species at two heights builds two different crowns.
        var small = new TreeProp { Id = "t", X = 0, Z = 0, Seed = 3, Style = new TreeStyle { Species = "oak", Height = 8 } };
        var large = new TreeProp { Id = "t", X = 0, Z = 0, Seed = 3, Style = new TreeStyle { Species = "oak", Height = 30 } };

        await Assert.That(Decorator.CanopyRadius(large)).IsGreaterThan(Decorator.CanopyRadius(small));
    }

    [Test]
    public async Task Every_vanilla_species_builds_a_silhouette_of_its_own()
    {
        // The picker offers six species, so six crowns have to come out — and what separates them is where a
        // crown carries its width. A conifer is widest where it meets the trunk and ends in a spire; an acacia
        // is a flat disc, wider than anything else and only a few courses deep; a blob is widest in between.
        var spruce = Crown("spruce");
        var acacia = Crown("acacia");
        var oak = Crown("oak");

        await Assert.That(spruce[0]).IsEqualTo(spruce.Max());
        await Assert.That(spruce[^1]).IsLessThan(spruce[0]);

        await Assert.That(acacia.Count).IsLessThanOrEqualTo(3);
        await Assert.That(acacia.Max()).IsGreaterThan(oak.Max());

        await Assert.That(oak[0]).IsLessThan(oak.Max());
        await Assert.That(oak[^1]).IsLessThan(oak.Max());

        // How wide the crown is at each of its courses, bottom first.
        List<int> Crown(string name)
        {
            var species = DressingPalette.Species.First(row => row.Name == name);
            var (world, top) = Plateau();
            Decorator.Decorate(world, Context(top,
                [new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = name, Height = species.Height } }]));

            return [.. Placed(world, top.Keys, 8, 40).Where(b => b.Id is Blocks.Leaves or Blocks.Leaves2)
                .GroupBy(b => b.Y).OrderBy(course => course.Key)
                .Select(course => course.Max(b => b.X) - course.Min(b => b.X) + 1)];
        }
    }

    [Test]
    public async Task A_vanilla_tree_comes_out_the_height_it_was_asked_for()
    {
        // Height is the number in the inspector, so a tree that overshot it would make the slider a lie — and
        // a tree's height is a sightline, which is a thing about how the map plays.
        foreach (var species in DressingPalette.Species)
        foreach (var height in (double[])[8, 14, 22])
        {
            var (world, top) = Plateau();
            Decorator.Decorate(world, Context(top,
                [new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = species.Name, Height = height } }]));

            var tree = Placed(world, top.Keys, 8, 40).ToList();
            var courses = tree.Max(b => b.Y) - 8 + 1;
            await Assert.That(Math.Abs(courses - height)).IsLessThanOrEqualTo(2);
        }
    }

    /// <summary><b>A prop seats on its feet and is written wherever it meets air, so clearing the seat is not
    /// the same as fitting.</b> The ground a building holds reaches one block past its stamp; a crown reaches
    /// as far as the tree is wide. What separates a prop worth naming from one that merely brushed something
    /// is whether the clip cut a piece off its own footing and left it in the air.</summary>
    [Test]
    public async Task A_tree_that_loses_a_limb_to_a_wall_it_stands_clear_of_is_named()
    {
        // A wall taller than the tree, eight blocks east of the stem — far enough that the seat is clear and
        // most of the tree still lands, and near enough that the crown reaches into it. An acacia because its
        // canopy is the widest the species table carries: a flat disc, so it meets a wall the others clear.
        var (world, top) = Wall(gap: 8);
        var report = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "acacia", X = 0, Z = 0, Seed = 7, Style = new TreeStyle { Species = "acacia", Height = 20 } }]));

        var cut = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.PropCut);
        await Assert.That(cut).IsNotNull();
        await Assert.That(cut!.Severity).IsEqualTo(Severity.Complaint);   // the tree is in the world, as it fell
        await Assert.That(cut.Message).Contains("acacia");
        await Assert.That(report.Trees).IsEqualTo(1);                     // and it is not declined
    }

    /// <summary>Every block a clipped tree did not land is named with where it would have stood and what stood
    /// there, and the clips are exactly the blocks the wall kept.</summary>
    [Test]
    public async Task Every_block_a_clipped_tree_did_not_land_is_named_with_what_stood_there()
    {
        var (world, top) = Wall(gap: 8);
        var record = new WorldProvenance();
        var clipped = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "acacia", X = 0, Z = 0, Seed = 7, Style = new TreeStyle { Species = "acacia", Height = 20 } }]), record);

        await Assert.That(clipped.Clips.Count).IsGreaterThan(0);
        foreach (var clip in clipped.Clips)
        {
            await Assert.That(clip.Owner).IsEqualTo(new PieceId("tree", "acacia", 0));
            await Assert.That(clip.Stood).IsEqualTo(Blocks.IronBlock);
            await Assert.That(world.GetBlock(clip.X, clip.Y, clip.Z).Id).IsEqualTo(Blocks.IronBlock);
        }
        var (open, openTop) = Wall(gap: 40);
        var openRecord = new WorldProvenance();
        var whole = Decorator.Decorate(open, Context(openTop,
            [new TreeProp { Id = "acacia", X = 0, Z = 0, Seed = 7, Style = new TreeStyle { Species = "acacia", Height = 20 } }]), openRecord);
        await Assert.That(whole.Clips).IsEmpty();
    }

    /// <summary><b>A boulder is placed whole.</b> Its stamp states every block it covers, so a rock flattened
    /// along a wall carries the blocks the wall kept as missing, and the clip's allowance a tree is held to says
    /// nothing about it: what a whole prop lacks is the World check's to name.</summary>
    [Test]
    public async Task A_boulder_flattened_against_a_wall_states_the_blocks_the_wall_kept()
    {
        var (bare, bareTop) = Wall(gap: 40);
        var open = Decorator.Decorate(bare, Context(bareTop, [Erratic()]));
        var (world, top) = Wall(gap: 2);
        var report = Decorator.Decorate(world, Context(top, [Erratic()]));

        var stamp = report.WholeStamps.Single();
        await Assert.That(stamp.Owner).IsEqualTo(new PieceId(PieceKinds.Boulder, "rock", 0));
        await Assert.That(open.WholeStamps.Single().Missing(bare)).IsEmpty();
        await Assert.That(stamp.Missing(world).Count()).IsGreaterThan(0);
        await Assert.That(stamp.Missing(world).All(block => world.GetBlock(block.X, block.Y, block.Z).Id == Blocks.IronBlock))
            .IsTrue();
        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.PropCut)).IsFalse();

        static BoulderProp Erratic() => new() { Id = "rock", X = 0, Z = 0, Seed = 7,
            Style = new BoulderStyle { Size = 7, Mossy = false, Rock = new SolidMaterial(Blocks.Cobblestone) } };
    }

    /// <summary>A building's stamp is every block it set, and a block taken from it afterwards is missing.</summary>
    [Test]
    public async Task A_house_states_the_blocks_it_stamped_and_a_block_taken_later_is_missing()
    {
        var (world, top) = Plateau();
        var report = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[12, 12], [20, 20]])], Style = new HouseStyle() }]));

        var stamp = report.WholeStamps.Single();
        await Assert.That(stamp.Owner).IsEqualTo(new PieceId(PieceKinds.House, "h", 0));
        await Assert.That(stamp.Blocks.Count).IsGreaterThan(100);
        await Assert.That(stamp.Missing(world)).IsEmpty();

        var wall = stamp.Blocks.First(block => block.Y > 8);
        world.SetBlock(wall.X, wall.Y, wall.Z, Blocks.Air);
        await Assert.That(stamp.Missing(world).Single()).IsEqualTo(wall);
    }

    /// <summary>And a small tree at the same clearance the big one is named at. A crown two or three blocks
    /// wide never reaches the wall, so the rule is about the prop's own reach and not about how close the
    /// seat rule lets it stand.</summary>
    [Test]
    public async Task A_small_tree_at_the_same_clearance_says_nothing()
    {
        var (world, top) = Wall(gap: 8);
        var report = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "acacia", X = 0, Z = 0, Seed = 7, Style = new TreeStyle { Species = "acacia", Height = 8 } }]));

        await Assert.That(report.Trees).IsEqualTo(1);
        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.PropCut)).IsFalse();
    }

    /// <summary>A plate with a wall standing on it `gap` blocks east of the origin, taller than anything these
    /// tests place, so the obstruction is the wall rather than the top of it.</summary>
    /// <summary><b>The same rule from underneath: a prop buried by the ground it seats on.</b> A prop seats on
    /// the lowest column its feet cover, which is what lets it sit into a slope — and where that column is a
    /// step below its neighbours the body is written into ground standing over it and almost none of it lands.
    /// What does land rests on real ground, so nothing is severed and the severing count stays nought however
    /// much of the tree went missing: measured here, 129 of 137 blocks blocked, 0 severed, 8 in the world — a
    /// pancake of leaves lying on a mesa. The share is the reading that sees it.</summary>
    [Test]
    public async Task A_tree_seated_a_step_below_its_neighbours_and_buried_by_them_is_named()
    {
        var (world, top) = Sunken(rise: 9);
        var report = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "oak", X = -1, Z = 0, Seed = 7,
                            Style = new TreeStyle { Species = "oak", Height = 10 } }]));

        var cut = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.PropCut);
        await Assert.That(cut).IsNotNull();
        await Assert.That(cut!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(cut.Message).Contains("oak");
        await Assert.That(cut.Message).Contains("inside something already standing");
        await Assert.That(report.Trees).IsEqualTo(1);                     // it is in the world, as it fell
    }

    /// <summary>And a tree beside a step it merely stands over says nothing: being clipped is not the fault,
    /// and the same tree a block back from a nine-course rise keeps enough of itself to read as a tree.
    /// </summary>
    [Test]
    public async Task A_tree_beside_a_step_it_stands_over_says_nothing()
    {
        var (world, top) = Stepped(rise: 9);
        var report = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "oak", X = -1, Z = 0, Seed = 7,
                            Style = new TreeStyle { Species = "oak", Height = 10 } }]));

        await Assert.That(report.Trees).IsEqualTo(1);
        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.PropCut)).IsFalse();
    }

    // One column at (-1, 0) standing `rise` courses below everything around it — the shape a stepped mesa
    // leaves under a trunk that seats on the bottom of a step.
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Sunken(int rise)
        => Terrain((x, z) => x == -1 && z == 0 ? 7 : 7 + rise);

    // Ground that steps up by `rise` at x = 0: the half at x < 0 stands at y 8, the half from x = 0 up stands
    // `rise` higher.
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Stepped(int rise)
        => Terrain((x, z) => x >= 0 ? 7 + rise : 7);

    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Terrain(Func<int, int, int> heightAt)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = -40; z < 40; z++)
        for (var x = -40; x < 40; x++)
        {
            var height = heightAt(x, z);
            for (var y = 0; y < height; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, height, z, Blocks.Grass);
            top[(x, z)] = height + 1;
        }
        return (world, top);
    }

    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Wall(int gap)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = -40; z < 40; z++)
        for (var x = -40; x < 40; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 7, z, Blocks.Grass);
            top[(x, z)] = 8;
        }
        for (var y = 8; y < 48; y++)
        for (var z = -14; z < 14; z++)
        for (var x = gap; x < gap + 6; x++)
            world.SetBlock(x, y, z, Blocks.IronBlock, 0);
        return (world, top);
    }

    /// <summary>Every block standing over the plate <see cref="Wall"/> builds, the wall's own excluded.</summary>
    private static IEnumerable<(int X, int Y, int Z, int Id)> Cells(VoxelWorld world)
    {
        for (var y = 8; y < 70; y++)
        for (var z = -40; z < 40; z++)
        for (var x = -40; x < 40; x++)
        {
            var block = world.GetBlock(x, y, z);
            if (block.Id is not (Blocks.Air or Blocks.IronBlock)) yield return (x, y, z, block.Id);
        }
    }

    [Test]
    public async Task A_boulder_stands_on_the_ground_and_is_bedded_into_it()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "b", X = 20, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 5, Mossy = false } }]));

        await Assert.That(tally.Boulders).IsEqualTo(1);
        // The blocks the rock is cut from, whatever its recipe says — the seating is what is being measured,
        // and a rock made of one block and a rock made of three are bedded alike.
        var cut = Materials.BlocksOf(BoulderStyle.DefaultRock).Select(block => block.Id).ToHashSet();
        var rock = Placed(world, top.Keys, 4, 20).Where(b => cut.Contains(b.Id) && b.Y >= 8).ToList();
        // An erratic is a mass left standing on a surface, so its bulk is over the ground …
        await Assert.That(rock.Max(b => b.Y)).IsGreaterThanOrEqualTo(13);
        // … and only its foot is under, which is what stops a course of turf showing daylight beneath it.
        await Assert.That(world.GetBlock(20, 7, 20).Id).IsNotEqualTo(Blocks.Grass);
        await Assert.That(cut).Contains(world.GetBlock(20, 7, 20).Id);
    }

    [Test]
    public async Task Every_leaf_carries_the_no_decay_bit()
    {
        // A leaf placed without the flag is checked for decay and the crown falls apart the moment a player
        // joins — a built map has no growing tree behind it.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5 }]));

        var leaves = Placed(world, top.Keys, 8, 40).Where(b => b.Id == Blocks.Leaves).ToList();
        await Assert.That(leaves).IsNotEmpty();
        await Assert.That(leaves.All(b => (b.Data & DressingPalette.LeafNoDecay) != 0)).IsTrue();
    }

    [Test]
    public async Task Every_log_is_the_all_bark_variant()
    {
        // A built tree's wood is scenery, so it wears bark on every face rather than the pale end grain of an
        // upright log wherever a limb turns. The wood the log paints as still reads through the low two bits.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = "birch", Height = 16 } }]));

        var logs = Placed(world, top.Keys, 8, 40).Where(b => b.Id == Blocks.Log).ToList();
        await Assert.That(logs).IsNotEmpty();
        await Assert.That(logs.All(b => (b.Data & DressingPalette.LogAllBark) == DressingPalette.LogAllBark)).IsTrue();
        await Assert.That(logs.All(b => (b.Data & 3) == 2)).IsTrue();   // still birch
    }

    // ── paths repaint, they do not build ───────────────────────────────────────────────────────────
    [Test]
    public async Task A_path_swaps_the_surface_it_crosses_and_adds_no_cell()
    {
        // The distinction the phase is built on: terrain is the draw phase's, a finish is dressing's. A path
        // that added a cell would lift itself into a kerb and would belong in the other phase.
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [new StrokeProp
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Seed = 5,
            Pave = new SolidMaterial(Blocks.Gravel),
        }]));

        await Assert.That(tally.PathCells).IsGreaterThan(60);
        await Assert.That(Placed(world, top.Keys, 8, 40)).IsEmpty();          // nothing above the surface
        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.Gravel);
        await Assert.That(world.GetBlock(20, 7, 30).Id).IsEqualTo(Blocks.Grass);   // clear of the stroke
    }

    [Test]
    public async Task The_style_is_what_separates_a_road_from_a_trail_from_stones()
    {
        // Three gates on one distance field. Solid paves its whole band; worn thins it; stones leave the gaps
        // that make them stones — which is exactly what a single closed outline could not express.
        int Paved(StrokeStyle style, double coverage = 0.7)
        {
            var (world, top) = Plateau();
            return Decorator.Decorate(world, Context(top, [new StrokeProp
            {
                Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Style = style, Coverage = coverage, Seed = 5,
                Pave = new SolidMaterial(Blocks.Gravel),
            }])).PathCells;
        }

        var solid = Paved(StrokeStyle.Solid);
        await Assert.That(Paved(StrokeStyle.Worn, 0.5)).IsLessThan(solid);
        await Assert.That(Paved(StrokeStyle.Stones)).IsLessThan(solid);
        await Assert.That(Paved(StrokeStyle.Stones)).IsGreaterThan(0);
        await Assert.That(Paved(StrokeStyle.Tapered)).IsLessThan(solid);       // thin at both ends
    }

    [Test]
    public async Task A_patterned_pave_spends_every_material_it_was_given()
    {
        // The paving is a terrain material, resolved cell by cell — so a cobbled road is a cell pattern at a
        // small patch size rather than a mode of the stroke, and every material in it reaches the ground.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new StrokeProp
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 3, Seed = 5,
            Pave = new CellMaterial(5, 3, 100, 0,
            [
                new SolidMaterial(Blocks.Cobblestone), new SolidMaterial(Blocks.Gravel), new SolidMaterial(Blocks.Stone),
            ]),
        }]));

        var paved = top.Keys.Select(cell => world.GetBlock(cell.X, 7, cell.Z).Id).ToHashSet();
        await Assert.That(paved).Contains(Blocks.Cobblestone);
        await Assert.That(paved).Contains(Blocks.Gravel);
        await Assert.That(paved).Contains(Blocks.Stone);
    }

    [Test]
    public async Task A_path_does_not_eat_what_the_map_is_played_through()
    {
        // A monument's wool standing on a column the stroke crosses. The painter skips a stamped surface for
        // the same reason, and a route has even less claim on one.
        var (world, top) = Plateau();
        world.SetBlock(20, 7, 20, Blocks.Wool, 14);

        Decorator.Decorate(world, Context(top, [new StrokeProp
        {
            Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Seed = 5, Pave = new SolidMaterial(Blocks.Gravel),
        }]));

        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.Wool);
    }

    [Test]
    public async Task Nothing_grows_through_a_road()
    {
        // The one ordering rule the pass has: paths go down first and their cells become bare ground.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top,
        [
            new StrokeProp { Id = "p", Points = [[4, 20], [35, 20]], Radius = 3, Seed = 5, Pave = new SolidMaterial(Blocks.Gravel) },
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 },
        ]));

        var overRoad = Placed(world, [(20, 20), (18, 20), (24, 20)], 8, 10).ToList();
        await Assert.That(overRoad).IsEmpty();
    }

    // ── a copied body's own block states (DR-FACE) ──────────────────────────────────────────────────

    /// <summary>A little oak with one vine curtain, hung on the face the caller names.</summary>
    private static TreeProp Vined(int vineData) => new()
    {
        Id = "fenoak", StyleKey = "fenoak-1", X = 20, Z = 20, Seed = 3,
        Style = new TreeStyle
        {
            Form = TreeForm.Copied,
            Body =
            [
                [0, 0, 0, Blocks.Log, 0], [0, 1, 0, Blocks.Log, 0], [0, 2, 0, Blocks.Log, 0],
                [0, 3, 0, Blocks.Leaves, 0], [1, 3, 0, Blocks.Leaves, 0], [-1, 3, 0, Blocks.Leaves, 0],
                [0, 3, 1, Blocks.Leaves, 0], [0, 3, -1, Blocks.Leaves, 0],
                // The curtain hangs at (2, 3, 0), clinging to the leaf at (1, 3, 0) — its west side.
                [2, 3, 0, Blocks.Vine, vineData], [2, 2, 0, Blocks.Vine, vineData],
            ],
        },
    };

    /// <summary><b>A vine's data is the set of sides it clings to, so a side naming air hangs on nothing.</b>
    /// A copy that gives a vine a face-pair — 5 (north|south) or 10 (west|east) — so that whichever side the
    /// leaf is on is among them has the other naming air, and what a player sees is a vine with two faces in
    /// one block. The pair protects nothing from the orbit: `BlockGeometry.Turned` turns vine data.</summary>
    [Test]
    public async Task A_copied_body_naming_a_vine_face_with_nothing_behind_it_is_named()
    {
        var (world, top) = Plateau();
        var report = Decorator.Decorate(world, Context(top, [Vined(vineData: 10)]));   // west|east

        var face = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.UnheldFace);
        await Assert.That(face).IsNotNull();
        await Assert.That(face!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(face.Message).Contains("fenoak-1");
        await Assert.That(face.SubjectIds).Contains("fenoak-1");
    }

    /// <summary>The one face the leaf is actually on says nothing — which is the answer, and it survives the
    /// orbit on its own.</summary>
    [Test]
    public async Task A_vine_naming_only_the_side_it_hangs_from_says_nothing()
    {
        var (world, top) = Plateau();
        var report = Decorator.Decorate(world, Context(top, [Vined(vineData: 2)]));    // west alone

        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.UnheldFace)).IsFalse();
    }

    /// <summary>A template willow is written in the willow's own wood — dark-oak bark under oak leaves that
    /// never decay — and its curtains reach down toward the ground it stands on.</summary>
    [Test]
    public async Task A_willow_is_dark_oak_under_oak_leaves_and_its_curtains_hang()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "w", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = "willow", Height = 11 } }]));

        await Assert.That(tally.Trees).IsEqualTo(1);
        await Assert.That(world.GetBlock(20, 8, 20)).IsEqualTo((Blocks.Log2, 1 | DressingPalette.LogAllBark));
        var leaves = new List<(int X, int Y, int Z)>();
        for (var x = 10; x <= 30; x++)
        for (var z = 10; z <= 30; z++)
        for (var y = 8; y < 24; y++)
            if (world.GetBlock(x, y, z).Id == Blocks.Leaves) leaves.Add((x, y, z));
        await Assert.That(leaves.Count).IsGreaterThan(100);
        await Assert.That(leaves.All(cell => world.GetBlock(cell.X, cell.Y, cell.Z).Data == DressingPalette.LeafNoDecay))
            .IsTrue();
        await Assert.That(leaves.Min(cell => cell.Y)).IsLessThanOrEqualTo(11);
    }

    /// <summary>On sand the overlay grows what 1.8 lets stand on it and nothing else: dead bushes, never a
    /// grass tuft, fern or flower, which drop off sand at the first update.</summary>
    [Test]
    public async Task Sand_grows_dead_bushes_and_never_grass_or_flowers()
    {
        var (world, top) = Plateau(surfaceBlock: Blocks.Sand);
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0, DeadBushShare: 1.0), Seed = 7 }]));

        var grown = Enumerable.Range(0, 40).SelectMany(x => Enumerable.Range(0, 40).Select(z => world.GetBlock(x, 8, z).Id))
            .Where(id => id != Blocks.Air).ToList();
        await Assert.That(grown.Count).IsGreaterThan(20);
        await Assert.That(grown.All(id => id == DressingPalette.DeadBushBlock)).IsTrue();
    }

    /// <summary><b>A plant does not ask how steep the ground is</b> (the author's ruling): one block, held up by
    /// the block under it, grows on a face exactly as on a meadow. A grass ramp rising two courses a cell, 63°,
    /// grows its cover in every column.</summary>
    [Test]
    public async Task A_plant_grows_on_a_face_as_on_a_meadow()
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 20; z++)
        for (var x = 0; x < 20; x++)
        {
            var height = 8 + 2 * x;
            for (var y = 0; y < height - 1; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, height - 1, z, Blocks.Grass);
            top[(x, z)] = height;
        }
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(20), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 }]));

        var face = top.Keys.Where(cell => cell.X is > 1 and < 18 && cell.Z is > 1 and < 18).ToList();
        await Assert.That(face.All(cell => SurfaceGradient.Degrees(top, cell.X, cell.Z) >= 60)).IsTrue();
        await Assert.That(face.All(cell => world.GetBlock(cell.X, top[cell], cell.Z).Id != Blocks.Air)).IsTrue();
    }

    /// <summary>A plateau painted in three strips across x: grass to x 12, podzol to x 25, mycelium beyond.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Strips()
    {
        var (world, top) = Plateau();
        for (var z = 0; z < 40; z++)
        for (var x = 13; x < 40; x++)
            world.SetBlock(x, 7, z, x < 26 ? Blocks.Dirt : Blocks.Mycelium, x < 26 ? DressingPalette.PodzolData : 0);
        return (world, top);
    }

    private static bool IsMushroom(int blockId) =>
        blockId is DressingPalette.BrownMushroomBlock or DressingPalette.RedMushroomBlock;

    /// <summary>What stands on each strip's surface, column by column.</summary>
    private static List<(int X, int Id)> Grown(VoxelWorld world, Dictionary<(int X, int Z), int> top) =>
        top.Keys.Select(cell => (cell.X, world.GetBlock(cell.X, 8, cell.Z).Id)).Where(cell => cell.Id != Blocks.Air).ToList();

    /// <summary><b>Podzol and mycelium grow mushrooms, and grass never does.</b> A mushroom keeps by day only to
    /// those two, so the share is drawn there alone: podzol grows the rest of its cover as any dirt does, and
    /// mycelium grows nothing else. Brown outnumbers red, two in three.</summary>
    [Test]
    public async Task Podzol_and_mycelium_grow_mushrooms_and_grass_never_does()
    {
        var (world, top) = Strips();
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0, MushroomShare: 0.5), Seed = 7 }]));

        var grown = Grown(world, top);
        var grass = grown.Where(cell => cell.X < 13).ToList();
        var podzol = grown.Where(cell => cell.X is >= 13 and < 26).ToList();
        var mycelium = grown.Where(cell => cell.X >= 26).ToList();
        await Assert.That(grass.Count).IsGreaterThan(200);
        await Assert.That(grass.Any(cell => IsMushroom(cell.Id))).IsFalse();
        await Assert.That(podzol.Count(cell => IsMushroom(cell.Id))).IsGreaterThan(40);
        await Assert.That(podzol.Count(cell => cell.Id == DressingPalette.TallGrassBlock)).IsGreaterThan(40);
        await Assert.That(mycelium.Count).IsGreaterThan(40);
        await Assert.That(mycelium.All(cell => IsMushroom(cell.Id))).IsTrue();
        var red = grown.Count(cell => cell.Id == DressingPalette.RedMushroomBlock);
        await Assert.That(red).IsGreaterThan(0);
        await Assert.That(grown.Count(cell => cell.Id == DressingPalette.BrownMushroomBlock)).IsGreaterThan(red);
    }

    /// <summary><b>Without a mushroom share nothing grows one</b>: podzol carries grass and fern as any dirt
    /// does, and mycelium stays bare.</summary>
    [Test]
    public async Task Without_a_mushroom_share_mycelium_stays_bare()
    {
        var (world, top) = Strips();
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 }]));

        var grown = Grown(world, top);
        await Assert.That(grown.Any(cell => IsMushroom(cell.Id))).IsFalse();
        await Assert.That(grown.Count(cell => cell.X is >= 13 and < 26)).IsGreaterThan(200);
        await Assert.That(grown.Any(cell => cell.X >= 26)).IsFalse();
    }

    /// <summary>A plateau of farmland from x 13 on, grass before it.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Field()
    {
        var (world, top) = Plateau();
        for (var z = 0; z < 40; z++)
        for (var x = 13; x < 40; x++)
            world.SetBlock(x, 7, z, Blocks.Farmland, 7);
        return (world, top);
    }

    /// <summary>The farmland cells the outline <see cref="AreaOver"/>(40) covers: its far row and column fall
    /// outside the ring.</summary>
    private static IEnumerable<(int X, int Z)> Sown(Dictionary<(int X, int Z), int> top) =>
        top.Keys.Where(cell => cell.X is >= 13 and < 39 && cell.Z < 39);

    private static bool IsCrop(int blockId) =>
        blockId is DressingPalette.WheatBlock or DressingPalette.CarrotsBlock or DressingPalette.PotatoesBlock;

    /// <summary><b>Farmland grows a crop and nothing else, and grass never grows one.</b> A field is sown rather
    /// than grown wild, so a thin <c>Coverage</c> does not thin it: at a crop share of 1 every farmland cell
    /// carries a crop, and both crops the spec names come up.</summary>
    [Test]
    public async Task Farmland_is_sown_whole_and_grass_never_grows_a_crop()
    {
        var (world, top) = Field();
        Decorator.Decorate(world, Context(top,
            [new FloraProp
            {
                Id = "f", Points = AreaOver(40), Seed = 7,
                Spec = new FloraSpec(Coverage: 0.2, CropShare: 1.0, Crops: [CropKinds.Wheat, CropKinds.Potatoes], Scale: 6),
            }]));

        var grown = Grown(world, top);
        await Assert.That(Sown(top).All(cell => IsCrop(world.GetBlock(cell.X, 8, cell.Z).Id))).IsTrue();
        await Assert.That(grown.Any(cell => cell.X < 13 && IsCrop(cell.Id))).IsFalse();
        await Assert.That(grown.Any(cell => cell.X >= 13 && !IsCrop(cell.Id))).IsFalse();
        await Assert.That(grown.Any(cell => cell.Id == DressingPalette.WheatBlock)).IsTrue();
        await Assert.That(grown.Any(cell => cell.Id == DressingPalette.PotatoesBlock)).IsTrue();
        await Assert.That(grown.Any(cell => cell.Id == DressingPalette.CarrotsBlock)).IsFalse();
    }

    /// <summary><b>One crop to a plot, at one ripeness give or take a stage.</b> Every plot of
    /// <c>Scale</c> blocks across carries a single crop, and its stages span at most three adjacent ones: the
    /// plot's own, and a fifth of its cells one behind.</summary>
    [Test]
    public async Task A_plot_is_one_crop_at_one_ripeness()
    {
        var (world, top) = Field();
        Decorator.Decorate(world, Context(top,
            [new FloraProp
            {
                Id = "f", Points = AreaOver(40), Seed = 11,
                Spec = new FloraSpec(CropShare: 1.0, Crops: [.. CropKinds.All], Ripeness: 0.5, Scale: 8),
            }]));

        var plots = Sown(top).Where(cell => cell.X >= 16)
            .Select(cell => (Plot: (cell.X / 8, cell.Z / 8), Block: world.GetBlock(cell.X, 8, cell.Z)))
            .GroupBy(cell => cell.Plot).ToList();
        await Assert.That(plots.All(plot => plot.Select(cell => cell.Block.Id).Distinct().Count() == 1)).IsTrue();
        await Assert.That(plots.All(plot => plot.Max(cell => cell.Block.Data) - plot.Min(cell => cell.Block.Data) <= 1)).IsTrue();
        await Assert.That(plots.Select(plot => plot.First().Block.Id).Distinct().Count()).IsGreaterThan(1);
    }

    /// <summary><b>Ripeness moves the whole field</b>: just sown stands at the first stages, ready at the last,
    /// and nothing passes the crop's last stage.</summary>
    [Test]
    public async Task Ripeness_moves_the_whole_field()
    {
        IReadOnlyList<int> Stages(double ripeness)
        {
            var (world, top) = Field();
            Decorator.Decorate(world, Context(top,
                [new FloraProp { Id = "f", Points = AreaOver(40), Seed = 5, Spec = new FloraSpec(CropShare: 1.0, Ripeness: ripeness) }]));
            return [.. Sown(top).Select(cell => world.GetBlock(cell.X, 8, cell.Z).Data)];
        }

        var sown = Stages(0.0);
        var ready = Stages(1.0);
        await Assert.That(sown.Max()).IsLessThanOrEqualTo(1);
        await Assert.That(ready.Min()).IsGreaterThanOrEqualTo(DressingPalette.CropRipe - 2);
        await Assert.That(ready.Max()).IsEqualTo(DressingPalette.CropRipe);
        await Assert.That(ready.Count(stage => stage == DressingPalette.CropRipe)).IsGreaterThan(ready.Count / 2);
    }

    /// <summary><b>Without a crop share farmland stays bare</b>: no crop, and no grass or flower either.</summary>
    [Test]
    public async Task Without_a_crop_share_farmland_stays_bare()
    {
        var (world, top) = Field();
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 }]));

        var grown = Grown(world, top);
        await Assert.That(grown.Count(cell => cell.X < 13)).IsGreaterThan(200);
        await Assert.That(grown.Any(cell => cell.X >= 13)).IsFalse();
    }

    /// <summary>A field fanned about the board's centre is sown alike at every image: the same crop at the
    /// same stage.</summary>
    [Test]
    public async Task A_mirrored_field_is_sown_alike()
    {
        var (world, top) = Plateau(surfaceBlock: Blocks.Farmland);
        Decorator.Decorate(world, Context(top,
            [new FloraProp
            {
                Id = "f", Points = [[0, 0], [40, 0], [40, 20], [0, 20]], Seed = 3,
                Spec = new FloraSpec(CropShare: 0.8, Crops: [.. CropKinds.All], Ripeness: 0.6, Scale: 5),
            }], symmetry: "rot_180", centerX: 20, centerZ: 20));

        var sown = 0;
        for (var x = 0; x < 40; x++)
        for (var z = 0; z < 20; z++)
        {
            var cell = world.GetBlock(x, 8, z);
            var image = world.GetBlock(39 - x, 8, 39 - z);
            if (IsCrop(cell.Id)) sown++;
            await Assert.That(image).IsEqualTo(cell);
        }
        await Assert.That(sown).IsGreaterThan(400);
    }

    /// <summary>Cacti on sand stand one to four blocks tall, never beside another cactus or anything solid, and
    /// a board fanned about its centre grows each one at every image.</summary>
    [Test]
    public async Task Cacti_stand_one_to_four_tall_apart_from_each_other_and_mirrored()
    {
        var (world, top) = Plateau(surfaceBlock: Blocks.Sand);
        Decorator.Decorate(world, Context(top,
            [new FloraProp
            {
                Id = "f", Points = [[0, 0], [40, 0], [40, 20], [0, 20]],
                Spec = new FloraSpec(Coverage: 1.0, CactusShare: 0.5), Seed = 7,
            }], symmetry: "rot_180", centerX: 20, centerZ: 20));

        int Tall(int x, int z)
        {
            var courses = 0;
            while (world.GetBlock(x, 8 + courses, z).Id == DressingPalette.CactusBlock) courses++;
            return courses;
        }
        var cacti = new List<(int X, int Z, int Tall)>();
        for (var x = 0; x < 40; x++)
        for (var z = 0; z < 40; z++)
            if (Tall(x, z) is > 0 and var tall) cacti.Add((x, z, tall));

        await Assert.That(cacti.Count).IsGreaterThan(4);
        await Assert.That(cacti.All(cactus => cactus.Tall is >= 1 and <= DressingPalette.CactusTallest)).IsTrue();
        await Assert.That(cacti.Select(cactus => cactus.Tall).Distinct().Count()).IsGreaterThan(1);
        var at = cacti.ToDictionary(cactus => (cactus.X, cactus.Z), cactus => cactus.Tall);
        await Assert.That(cacti.Any(cactus => at.ContainsKey((cactus.X + 1, cactus.Z)) || at.ContainsKey((cactus.X, cactus.Z + 1))))
            .IsFalse();
        await Assert.That(cacti.All(cactus => at.GetValueOrDefault((39 - cactus.X, 39 - cactus.Z)) == cactus.Tall)).IsTrue();
    }

    /// <summary>A cactus is cut short where a side stops being open: against a wall three blocks high it grows
    /// no higher than the course the wall starts beside it.</summary>
    [Test]
    public async Task A_cactus_grows_no_higher_than_its_sides_stay_open()
    {
        var (world, top) = Plateau(surfaceBlock: Blocks.Sand);
        for (var z = 0; z < 40; z++)
        for (var y = 9; y < 12; y++)
            world.SetBlock(21, y, z, Blocks.Stone);
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = [[20, 0], [21, 0], [21, 40], [20, 40]], Spec = new FloraSpec(Coverage: 1.0, CactusShare: 1.0), Seed = 3 }]));

        var standing = Enumerable.Range(0, 40).Where(z => world.GetBlock(20, 8, z).Id == DressingPalette.CactusBlock).ToList();
        await Assert.That(standing.Count).IsGreaterThan(0);
        await Assert.That(standing.All(z => world.GetBlock(20, 9, z).Id != DressingPalette.CactusBlock)).IsTrue();
    }

    /// <summary>The chest tile entities a world carries, by where they stand.</summary>
    private static Dictionary<(int X, int Y, int Z), fNbt.NbtCompound> Chests(VoxelWorld world)
    {
        var dir = Path.Combine(Path.GetTempPath(), "chests_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(world, dir);
            var tiles = new Dictionary<(int X, int Y, int Z), fNbt.NbtCompound>();
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var chunk in AnvilRegion.ReadChunks(mca))
                    if (chunk.Level.Get<fNbt.NbtList>("TileEntities") is { } list)
                        foreach (var tile in list.OfType<fNbt.NbtCompound>())
                            if (tile.Get<fNbt.NbtString>("id")?.Value == "Chest")
                                tiles[(tile.Get<fNbt.NbtInt>("x")!.Value, tile.Get<fNbt.NbtInt>("y")!.Value, tile.Get<fNbt.NbtInt>("z")!.Value)] = tile;
            return tiles;
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
    }

    private static readonly ChestItem[] ABowAndArrows =
    [
        new() { Item = "bow", Enchantments = [new ChestEnchantment { Name = "power", Level = 1 }] },
        new() { Item = "arrow", Count = 32 },
    ];

    /// <summary>A chest on the ground stands at every image of the board's orbit, fronting its own turn of the
    /// stated facing, and every image holds the stated stacks.</summary>
    [Test]
    public async Task A_chest_stands_at_every_image_fronting_its_turn_and_holding_what_it_was_given()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
            [new ChestProp { Id = "loot", X = 10, Z = 12, Items = ABowAndArrows }],
            symmetry: "rot_180", centerX: 20, centerZ: 20));

        await Assert.That(tally.Chests).IsEqualTo(2);
        await Assert.That(world.GetBlock(10, 8, 12)).IsEqualTo((Blocks.Chest, 2));
        await Assert.That(world.GetBlock(29, 8, 27)).IsEqualTo((Blocks.Chest, 3));
        var chests = Chests(world);
        await Assert.That(chests.Keys).IsEquivalentTo([(10, 8, 12), (29, 8, 27)]);
        foreach (var chest in chests.Values)
        {
            var items = chest.Get<fNbt.NbtList>("Items")!.OfType<fNbt.NbtCompound>().ToList();
            await Assert.That(items.Select(item => item.Get<fNbt.NbtString>("id")!.Value))
                .IsEquivalentTo(["minecraft:bow", "minecraft:arrow"]);
        }
    }

    /// <summary>A chest stated at a course stands exactly there on whatever holds it up — a deck, a made
    /// thing's floor — and is declined whole where an image has nothing under it.</summary>
    [Test]
    public async Task A_chest_stated_at_a_course_stands_on_the_deck_under_it()
    {
        var (world, top) = Plateau();
        foreach (var (x, z) in new[] { (10, 12), (29, 27) }) world.SetBlock(x, 17, z, Blocks.Planks);
        var tally = Decorator.Decorate(world, Context(top,
            [new ChestProp { Id = "deck", X = 10, Z = 12, Height = new Height.Absolute(18), Items = ABowAndArrows }],
            symmetry: "rot_180", centerX: 20, centerZ: 20));

        await Assert.That(tally.Chests).IsEqualTo(2);
        await Assert.That(Chests(world).Keys).IsEquivalentTo([(10, 18, 12), (29, 18, 27)]);

        var (bare, bareTop) = Plateau();
        bare.SetBlock(10, 17, 12, Blocks.Planks);
        var refused = Decorator.Decorate(bare, Context(bareTop,
            [new ChestProp { Id = "deck", X = 10, Z = 12, Height = new Height.Absolute(18), Items = ABowAndArrows }],
            symmetry: "rot_180", centerX: 20, centerZ: 20));
        await Assert.That(refused.Chests).IsEqualTo(0);
        await Assert.That(bare.GetBlock(10, 18, 12).Id).IsEqualTo(Blocks.Air);
        await Assert.That(refused.Declines.Single().Rule).IsEqualTo(DressingRules.NoGround);
    }

    // ── water carves and fills ─────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_channel_cuts_a_bed_and_fills_it_with_water()
    {
        // The distinction water is built on: a path repaints the surface, water takes the surface *out*. So the
        // centerline is water down through several courses, over a bed floor — not a single repainted block.
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        await Assert.That(tally.FluidCells).IsGreaterThan(60);
        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.StationaryWater);   // the old surface, now water
        await Assert.That(world.GetBlock(20, 6, 20).Id).IsEqualTo(Blocks.StationaryWater);   // cut deeper on the line
        await Assert.That(world.GetBlock(20, 4, 20).Id).IsEqualTo(Blocks.Sand);              // a sand bed under it
        await Assert.That(world.GetBlock(20, 7, 34).Id).IsEqualTo(Blocks.Grass);             // clear of the channel + its beach
    }

    /// <summary>Ground of grass over stone, 60 by 40, its surface block at <paramref name="surface"/> of x.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Ground(Func<int, int> surface)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 40; z++)
        for (var x = 0; x < 60; x++)
        {
            var solid = surface(x);
            for (var y = 0; y < solid; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, solid, z, Blocks.Grass);
            top[(x, z)] = solid + 1;
        }
        return (world, top);
    }

    /// <summary>The highest course of water in a column, or null where it holds none.</summary>
    private static int? WaterLine(VoxelWorld world, int x, int z) =>
        Enumerable.Range(0, 40).Reverse().Cast<int?>()
                  .FirstOrDefault(y => world.GetBlock(x, y!.Value, z).Id == Blocks.StationaryWater);

    [Test]
    public async Task A_channel_down_a_slope_steps_down_in_reaches_and_never_stands_over_its_ground()
    {
        var (world, top) = Ground(x => 20 - x / 4);
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "beck", Points = [[2, 20], [57, 20]], Radius = 3, Depth = 2, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        var lines = Enumerable.Range(4, 52).Select(x => WaterLine(world, x, 20)).ToList();
        await Assert.That(lines.All(line => line is not null)).IsTrue();
        for (var at = 1; at < lines.Count; at++)
            await Assert.That(lines[at]!.Value).IsLessThanOrEqualTo(lines[at - 1]!.Value).Because($"the water climbs at x {at + 4}");
        await Assert.That(lines.Distinct().Count()).IsGreaterThan(1).Because("a channel down a slope is a chain of reaches");
        for (var x = 4; x < 56; x++)
            for (var z = 18; z <= 22; z++)
                if (WaterLine(world, x, z) is { } line)
                    await Assert.That(line).IsLessThanOrEqualTo(20 - x / 4).Because($"the water at ({x}, {z}) stands over its ground");
        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.DryEdge)).IsFalse()
            .Because("a fall into the channel's own lower reach is not a hole in its basin");
    }

    [Test]
    public async Task A_channel_the_symmetry_runs_back_onto_itself_holds_one_line_at_both_images()
    {
        var (world, top) = Ground(x => 12 + Math.Abs(2 * x + 1 - 60) / 8);
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "canal", Points = [[2, 20], [58, 20]], Radius = 3, Depth = 2, Seed = 5, Shore = 0, Edge = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }], symmetry: "rot_180", centerX: 30, centerZ: 20));

        var lines = Enumerable.Range(4, 52).Select(x => WaterLine(world, x, 20)).ToList();
        await Assert.That(lines.Distinct().Single()).IsEqualTo(12);
        for (var x = 0; x < 60; x++)
            for (var z = 0; z < 40; z++)
                for (var y = 0; y < 24; y++)
                    await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(world.GetBlock(59 - x, y, 39 - z).Id)
                        .Because($"({x}, {y}, {z}) differs from its image");
    }

    /// <summary><b>A hollow dug wider than the pool that fills it leaves a dry trench beside the water.</b>
    /// The bed a pool carves and the hollow it sits in are two statements about one lake — the second is
    /// usually a relief mark — and where the hollow reaches further the extra is excavated and holds nothing.
    /// `opus5-scarrow-delph`'s tarn is that lake: its relief `pan` digs z -8..7 to y4 and the fluid prop fills
    /// z -7..6, so both end rows are four courses of air with the water standing against them.</summary>
    [Test]
    public async Task Water_standing_against_a_dug_column_that_holds_none_is_named()
    {
        // A plateau with a two-block-wide slot cut across it, one course deeper than the pool's own bed, and
        // a pool that fills only part of the slot's length.
        var (world, top) = Plateau();
        for (var x = 0; x < 40; x++)
        for (var z = 24; z <= 25; z++)
        {
            for (var y = 4; y < 8; y++) world.SetBlock(x, y, z, Blocks.Air);
            top[(x, z)] = 5;                                  // the slot's own floor, well under the pool
        }

        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "tarn", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        var dry = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.DryEdge);
        await Assert.That(dry).IsNotNull();
        await Assert.That(dry!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(dry.Message).Contains("tarn");
    }

    /// <summary>And a pool that meets the board's own edge says nothing: a wall of water at the world's rim is
    /// what a coast is, and the neighbour there has no terrain column at all. The author's ruling, and the
    /// whole of what separates the two cases.</summary>
    [Test]
    public async Task Water_reaching_the_boards_edge_is_not_named()
    {
        // The plateau runs 0..39; the channel is drawn straight off its z = 0 side into the void.
        var (world, top) = Plateau();
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "inlet", Points = [[20, -6], [20, 14]], Radius = 4, Depth = 3, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.DryEdge)).IsFalse();
    }

    /// <summary><b>A pond drawn across a slope digs a pit as deep as the ground falls.</b> The water line is
    /// one plane — by default the lowest surface the body crosses — and every bed column standing above it is
    /// emptied down to it, so the depth the author stated bounds the bed and nothing bounds the bank.
    /// `opus5-mootgate`'s mere is that pond: two deep by its own word, and a five-course vertical wall from
    /// the grass at y16 down to the water at y11, all the way round.</summary>
    [Test]
    public async Task A_pool_that_cut_a_bank_taller_than_its_own_depth_is_named()
    {
        // Ground that steps up five courses across the pool's own footprint, which is what a relief mark
        // leaves under a pond drawn onto a slope.
        var (world, top) = Plateau();
        for (var x = 20; x < 40; x++)
        for (var z = 0; z < 40; z++)
        {
            for (var y = 8; y < 13; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 12, z, Blocks.Grass);
            top[(x, z)] = 13;
        }

        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "mere", Points = [[12, 20], [28, 20]], Radius = 4, Depth = 2, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        var bank = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.SteepBank);
        await Assert.That(bank).IsNotNull();
        await Assert.That(bank!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(bank.Message).Contains("mere");
        await Assert.That(bank.Message).Contains("more than its depth of 2 blocks");
    }

    /// <summary>And a body drawn on level ground says nothing: the carve then reaches nothing above its own
    /// line, which is what "fill the hollow that is there" looks like.</summary>
    [Test]
    public async Task A_pool_on_level_ground_is_not_named()
    {
        var (world, top) = Plateau();
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "mere", Points = [[12, 20], [28, 20]], Radius = 4, Depth = 2, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.SteepBank)).IsFalse();
    }

    [Test]
    public async Task A_channels_bank_is_a_material_the_shallows_and_the_beach_share()
    {
        // The bed floor and the shore are one material, not one block — a voronoi of sand, gravel and coarse
        // dirt by default. So the floor under the water and the beach beside it are drawn from the same palette.
        var (world, top) = Plateau();
        var bank = new HashSet<int> { Blocks.Sand, Blocks.Gravel, Blocks.Dirt };
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Shore = 4, Seed = 5,
        }]));

        // The bed floor under the centerline is one of the bank's blocks.
        await Assert.That(bank).Contains(world.GetBlock(20, 4, 20).Id);
        // A beach was laid: some grass columns off the water became bank material on the surface, and the water
        // itself is untouched grass nowhere near it.
        var beach = top.Keys.Count(cell => bank.Contains(world.GetBlock(cell.X, 7, cell.Z).Id)
            && world.GetBlock(cell.X, 7, cell.Z).Id != Blocks.StationaryWater);
        await Assert.That(beach).IsGreaterThan(0);
    }

    [Test]
    public async Task With_no_beach_the_water_meets_the_grass_at_its_edge()
    {
        // Shore 0 is a valid channel: a hard bank, no sand. Nothing but water and the bed is written, so the
        // grass runs right up to the water.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 3, Depth = 3, Shore = 0, Seed = 5,
            Bank = new SolidMaterial(Blocks.Sand),
        }]));

        // No sand on the surface anywhere — the bank only ever appears as the bed floor, below the water.
        var surfaceSand = top.Keys.Count(cell => world.GetBlock(cell.X, 7, cell.Z).Id == Blocks.Sand);
        await Assert.That(surfaceSand).IsEqualTo(0);
    }

    /// <summary>The channel the water tests below stand in: three courses of water, y 5–7, over a sand bed
    /// at y 4, running x 4–35 along z = 20, with no beach.</summary>
    private static FluidProp Channel(Fluid fluid = Fluid.Water) => new()
    {
        Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5, Shore = 0, Fluid = fluid,
        Bank = new SolidMaterial(Blocks.Sand),
    };

    /// <summary>The columns whose top course is open still water, and the ones a lily pad floats over.</summary>
    private static (List<(int X, int Z)> Open, List<(int X, int Z)> Pads) Water(VoxelWorld world, Dictionary<(int X, int Z), int> top) =>
        (top.Keys.Where(cell => world.GetBlock(cell.X, 7, cell.Z).Id == Blocks.StationaryWater
                                && world.GetBlock(cell.X, 8, cell.Z).Id is Blocks.Air or DressingPalette.LilyPad).ToList(),
         top.Keys.Where(cell => world.GetBlock(cell.X, 8, cell.Z).Id == DressingPalette.LilyPad).ToList());

    /// <summary><b>A flora area grows lily pads on the open still water inside it, and nothing else there.</b>
    /// A pad floats one course over the water's own surface wherever the cover's density field grows anything
    /// and the raft field clears the lily share, so at full coverage and share every open water cell carries
    /// one; the dry ground beside the channel grows its cover as before.</summary>
    [Test]
    public async Task Lily_pads_float_on_the_open_water_of_a_flora_area()
    {
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top,
        [
            Channel(),
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0, LilyShare: 1.0), Seed = 7 },
        ]));

        var (open, pads) = Water(world, top);
        await Assert.That(open.Count).IsGreaterThan(60);
        await Assert.That(pads.All(open.Contains)).IsTrue();
        await Assert.That(open.Where(cell => cell.X is > 1 and < 38).All(pads.Contains)).IsTrue();
        var dryCover = top.Keys.Count(cell => world.GetBlock(cell.X, 7, cell.Z).Id == Blocks.Grass
                                              && world.GetBlock(cell.X, 8, cell.Z).Id != Blocks.Air);
        await Assert.That(dryCover).IsGreaterThan(200);
    }

    [Test]
    public async Task Ground_cover_grows_within_a_things_spacing_and_never_on_the_thing()
    {
        var (world, top) = Plateau();
        KeepOut? kept(int x, int z) => x is >= 18 and <= 21 ? KeepOut.Thing : x is >= 16 and <= 23 ? KeepOut.Beside : null;
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 }],
            keptClear: kept));

        bool Covered((int X, int Z) cell) => world.GetBlock(cell.X, 8, cell.Z).Id != Blocks.Air;
        await Assert.That(top.Keys.Where(cell => kept(cell.X, cell.Z) == KeepOut.Beside).Count(Covered)).IsGreaterThan(20);
        await Assert.That(top.Keys.Where(cell => kept(cell.X, cell.Z) == KeepOut.Thing).Any(Covered)).IsFalse();
    }

    /// <summary><b>Water stays open unless the area states a lily share, and lava floats nothing.</b></summary>
    [Test]
    public async Task No_lily_pad_floats_without_a_lily_share_or_on_lava()
    {
        var (water, waterTop) = Plateau();
        Decorator.Decorate(water, Context(waterTop,
        [
            Channel(),
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 },
        ]));
        var (lava, lavaTop) = Plateau();
        Decorator.Decorate(lava, Context(lavaTop,
        [
            Channel(Fluid.Lava),
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0, LilyShare: 1.0), Seed = 7 },
        ]));

        await Assert.That(Water(water, waterTop).Pads).IsEmpty();
        await Assert.That(Water(water, waterTop).Open.Count).IsGreaterThan(60);
        var overLava = lavaTop.Keys.Count(cell => lava.GetBlock(cell.X, 7, cell.Z).Id == Blocks.StationaryLava
                                                  && lava.GetBlock(cell.X, 8, cell.Z).Id != Blocks.Air);
        await Assert.That(overLava).IsEqualTo(0);
    }

    /// <summary><b>Lily pads are read in the folded frame, so a mirrored board's halves float alike.</b></summary>
    [Test]
    public async Task A_mirrored_board_floats_its_lily_pads_alike_on_both_halves()
    {
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top,
        [
            Channel(),
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 0.6, LilyShare: 0.5), Seed = 7 },
        ], symmetry: "rot_180", centerX: 20, centerZ: 20));

        var (open, padList) = Water(world, top);
        var pads = padList.ToHashSet();
        await Assert.That(pads.Count).IsGreaterThan(10);
        await Assert.That(pads.Count).IsLessThan(open.Count);
        await Assert.That(pads.All(cell => pads.Contains((39 - cell.X, 39 - cell.Z)))).IsTrue();
    }

    /// <summary><b>A rock stands in the water.</b> It seats on the first course over the bed and writes through
    /// the water above it, and the cells it stands on are its own afterwards, so a second rock on them is
    /// refused by the first. The channel keeps its claim against everything else: a tree in the same water is
    /// refused by it.</summary>
    [Test]
    public async Task A_boulder_in_a_channel_seats_on_the_bed_and_the_water_refuses_a_tree()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
        [
            Channel(),
            new BoulderProp { Id = "b1", X = 20, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 2, Mossy = false } },
            new BoulderProp { Id = "b2", X = 20, Z = 20, Seed = 4, Style = new BoulderStyle { Size = 1, Mossy = false } },
            new TreeProp { Id = "t", X = 12, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 8 } },
        ]));

        await Assert.That(tally.Boulders).IsEqualTo(1);
        var rockTop = Enumerable.Range(5, 20).Last(y => world.GetBlock(20, y, 20).Id is not (Blocks.Air or Blocks.StationaryWater));
        await Assert.That(rockTop).IsGreaterThan(5);
        await Assert.That(Enumerable.Range(5, rockTop - 4).All(y => world.GetBlock(20, y, 20).Id
            is not (Blocks.Air or Blocks.StationaryWater))).IsTrue();

        var second = tally.Declines.Single(finding => finding.SubjectIds.Contains("b2"));
        await Assert.That(second.Rule).IsEqualTo(DressingRules.GroundTaken);
        await Assert.That(second.Message).Contains("'b1'");
        var tree = tally.Declines.Single(finding => finding.SubjectIds.Contains("t"));
        await Assert.That(tree.Rule).IsEqualTo(DressingRules.GroundTaken);
        await Assert.That(tree.Message).Contains("treeOffFluid fails tree:t#0");
    }

    [Test]
    public async Task Water_replaces_only_existing_terrain_and_never_floats()
    {
        // The rule the tool has to keep: it lowers the ground and fills the hollow, but it writes nothing into
        // what was already air. So there is no water above the old surface anywhere on the plateau.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5,
        }]));

        await Assert.That(Placed(world, top.Keys, 8, 40)).IsEmpty();   // nothing stands above the surface
    }

    [Test]
    public async Task A_stated_level_fills_a_basin_the_ground_has_no_surface_at()
    {
        // The case a derived line cannot answer: the ground is dug out, so the lowest surface the channel
        // crosses IS the basin floor and filling to it puts no water in the hole. A stated line fills to itself.
        var (world, top) = Plateau();
        for (var z = 14; z < 27; z++)
        for (var x = 14; x < 27; x++)
        {
            for (var y = 3; y <= 7; y++) world.SetBlock(x, y, z, Blocks.Air);
            world.SetBlock(x, 2, z, Blocks.Stone);
            top[(x, z)] = 3;
        }

        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[20, 16], [20, 24]], Radius = 6, Depth = 2, Shore = 0, Level = 6, Seed = 5,
        }]));

        // The basin holds water to the stated line and no further: y6 is water, y7 is the air above it.
        await Assert.That(world.GetBlock(20, 6, 20).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(20, 4, 20).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.Air);
        // And the basin floor is still the ground it was, not a shelf laid at line minus depth.
        await Assert.That(world.GetBlock(20, 2, 20).Id).IsEqualTo(Blocks.Stone);
    }

    [Test]
    public async Task A_stated_level_reaches_no_further_than_the_footprint()
    {
        // Water rises to the line inside the prop's own cells and nowhere else — the rim is the author's, and
        // the pass never floods outward looking for one.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[20, 16], [20, 24]], Radius = 3, Depth = 2, Shore = 0, Level = 9, Seed = 5,
        }]));

        await Assert.That(world.GetBlock(20, 9, 20).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(2, 9, 2).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Water_fills_the_air_beside_a_thing_standing_in_it_and_never_cuts_under_it()
    {
        // The harbour case: a hull floats in a pool and its columns are kept clear, so the pass must not
        // carve the seabed out from under it — and must still put water in the air beside it, a harbour dry
        // under the ship floating in it being no harbour.
        var (world, top) = Plateau();
        for (var z = 14; z < 27; z++)
        for (var x = 14; x < 27; x++)
        {
            for (var y = 3; y <= 7; y++) world.SetBlock(x, y, z, Blocks.Air);
            world.SetBlock(x, 2, z, Blocks.Stone);
            top[(x, z)] = 3;
        }
        // A hull two blocks thick floating at the line, over four columns of the basin.
        for (var z = 19; z < 22; z++)
        for (var x = 19; x < 22; x++)
        for (var y = 5; y <= 6; y++)
            world.SetBlock(x, y, z, Blocks.Planks, 1);

        KeepOut? hull(int x, int z) =>
            x is >= 19 and <= 21 && z is >= 19 and <= 21 ? KeepOut.Structure : null;
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "harbour", Shape = FluidShape.Pool, Points = [[14, 14], [26, 14], [26, 26], [14, 26]],
            Radius = 3, Depth = 2, Shore = 0, Level = 6, Seed = 5,
        }], keptClear: hull));

        // The basin holds water to the line, the hull is untouched, and the course under it is water rather
        // than a dry hole.
        await Assert.That(world.GetBlock(16, 6, 20).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(20, 5, 20)).IsEqualTo((Blocks.Planks, 1));
        await Assert.That(world.GetBlock(20, 6, 20)).IsEqualTo((Blocks.Planks, 1));
        await Assert.That(world.GetBlock(20, 4, 20).Id).IsEqualTo(Blocks.StationaryWater);
        // And the ground it stands over is the ground it stood over: no bed was cut beneath it.
        await Assert.That(world.GetBlock(20, 2, 20).Id).IsEqualTo(Blocks.Stone);
    }

    /// <summary>A channel across a door's approach on level ground: the kept columns are filled and never
    /// cut, and with the line at the ground no water stands on them. They are not the channel's in the
    /// placement, so no read draws water there, and <c>DR-HELD</c> names them.</summary>
    /// <summary>A body stated as lava fills its bed with stationary lava and nothing else changes: the same
    /// carve, the same line, the same bank.</summary>
    [Test]
    public async Task A_channel_of_lava_is_the_same_bed_filled_with_lava()
    {
        FluidProp Channel(Fluid fluid) => new()
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand), Fluid = fluid,
        };
        var (water, waterTop) = Plateau();
        var (lava, lavaTop) = Plateau();
        Decorator.Decorate(water, Context(waterTop, [Channel(Fluid.Water)]));
        Decorator.Decorate(lava, Context(lavaTop, [Channel(Fluid.Lava)]));

        var filled = 0;
        for (var x = 0; x < 40; x++)
        for (var z = 0; z < 40; z++)
        for (var y = 0; y < 12; y++)
        {
            var wet = water.GetBlock(x, y, z);
            var hot = lava.GetBlock(x, y, z);
            if (wet.Id == Blocks.StationaryWater)
            {
                filled++;
                await Assert.That(hot.Id).IsEqualTo(Blocks.StationaryLava);
            }
            else await Assert.That(hot).IsEqualTo(wet);
        }
        await Assert.That(filled).IsGreaterThan(60);
    }

    /// <summary>The fluid is a word on the prop, and a prop stating none is water.</summary>
    [Test]
    public async Task A_fluid_prop_reads_its_fluid_and_defaults_to_water()
    {
        var stated = DressingJson.Deserialize("""{"props":[{"kind":"fluid","id":"a","points":[[0,0],[4,0]],"fluid":"lava"},{"kind":"fluid","id":"b","points":[[0,0],[4,0]]}]}""");
        var props = stated.Props.OfType<FluidProp>().ToList();
        await Assert.That(props[0].Fluid).IsEqualTo(Fluid.Lava);
        await Assert.That(props[1].Fluid).IsEqualTo(Fluid.Water);
    }

    [Test]
    public async Task A_channel_left_dry_by_a_keep_out_is_not_claimed_as_fluid_and_is_named()
    {
        var (world, top) = Plateau();
        KeepOut? approach(int x, int z) => x is >= 18 and <= 21 ? KeepOut.Approach : null;
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "canal", Points = [[20, 4], [20, 35]], Radius = 5, Depth = 2, Seed = 5, Shore = 0,
            Bank = new SolidMaterial(Blocks.Sand),
        }], keptClear: approach));

        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.Grass);
        await Assert.That(world.GetBlock(16, 7, 20).Id).IsEqualTo(Blocks.StationaryWater);
        var water = report.Placements.Where(claim => claim.Piece.Kind == PieceKinds.Fluid).SelectMany(claim => claim.Cells)
            .ToHashSet();
        await Assert.That(water.Contains((16, 20))).IsTrue();
        await Assert.That(water.Any(cell => cell.X is >= 18 and <= 21)).IsFalse();

        var held = report.Declines.SingleOrDefault(finding => finding.Rule == DressingRules.HeldDry);
        await Assert.That(held).IsNotNull();
        await Assert.That(held!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(held.Message).Contains("canal");
        await Assert.That(held.Message).Contains("kept clear in front of a door");
    }

    [Test]
    public async Task A_pool_fills_a_ring_and_shelves_in_from_its_shore()
    {
        // A pool is the footprint a harbour needs: a filled outline rather than a stroked line, its bed one
        // block deep at the ring and full depth once the shelf is crossed.
        var (world, top) = Plateau(size: 60);
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "lake", Shape = FluidShape.Pool, Seed = 5, Shore = 0, Edge = 0,
            Points = [[10, 10], [50, 10], [50, 50], [10, 50]], Radius = 8, Depth = 5,
        }]));

        // Water across the whole ring, corners included — what a stroked channel cannot fill.
        foreach (var (x, z) in new[] { (12, 12), (48, 12), (12, 48), (48, 48), (30, 30) })
            await Assert.That(world.GetBlock(x, 7, z).Id).IsEqualTo(Blocks.StationaryWater);
        // And it shelves: the bed at the middle is cut deeper than the bed one block in from the shore.
        var atShore = Enumerable.Range(0, 8).Count(y => world.GetBlock(11, y, 30).Id == Blocks.StationaryWater);
        var atMiddle = Enumerable.Range(0, 8).Count(y => world.GetBlock(30, y, 30).Id == Blocks.StationaryWater);
        await Assert.That(atMiddle).IsGreaterThan(atShore);
    }

    /// <summary>The plateau with a hollow dug into it over x and z 14..25, its floor at y3, and one column
    /// at (20, 20) left standing in it as an island.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Hollow()
    {
        var (world, top) = Plateau();
        for (var z = 14; z <= 25; z++)
        for (var x = 14; x <= 25; x++)
        {
            if ((x, z) == (20, 20)) continue;
            for (var y = 4; y <= 7; y++) world.SetBlock(x, y, z, Blocks.Air);
            top[(x, z)] = 4;
        }
        return (world, top);
    }

    /// <summary><b>A basin fills the hollow and cuts nothing.</b> Its ring is drawn loose round the hollow,
    /// over ground that stands above the line, and that ground — the rim and the island — is left exactly
    /// as it stood, where a pool stating the same level cuts it down to the line.</summary>
    [Test]
    public async Task A_basin_fills_the_hollow_inside_its_ring_and_cuts_nothing()
    {
        var (world, top) = Hollow();
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "wash", Shape = FluidShape.Basin, Points = [[10, 10], [30, 10], [30, 30], [10, 30]],
            Level = 6, Shore = 0, Edge = 0, Seed = 5, Bank = new SolidMaterial(Blocks.Sand),
        }]));

        foreach (var y in new[] { 4, 5, 6 })
            await Assert.That(world.GetBlock(16, y, 16).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(16, 7, 16).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(16, 3, 16).Id).IsEqualTo(Blocks.Sand).Because("the floor the shallows show");
        foreach (var (x, z) in new[] { (12, 12), (28, 20), (20, 20) })
        {
            await Assert.That(world.GetBlock(x, 7, z).Id).IsEqualTo(Blocks.Grass)
                .Because($"({x}, {z}) stands above the line inside the ring, and a basin cuts nothing");
            await Assert.That(world.GetBlock(x, 6, z).Id).IsEqualTo(Blocks.Stone);
        }
        await Assert.That(report.Declines.Any(finding => finding.Rule == DressingRules.DryEdge)).IsFalse();
    }

    /// <summary>A basin's beach is measured from the water it holds, so it runs along the hollow's own edge
    /// and not along the ring drawn loose round it.</summary>
    [Test]
    public async Task A_basins_beach_follows_the_water_rather_than_the_ring()
    {
        var (world, top) = Hollow();
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "wash", Shape = FluidShape.Basin, Points = [[8, 8], [32, 8], [32, 32], [8, 32]],
            Level = 6, Shore = 2, ShoreWander = false, Edge = 0, Seed = 5, Bank = new SolidMaterial(Blocks.Sand),
        }]));

        foreach (var x in new[] { 12, 13 })
            await Assert.That(world.GetBlock(x, 7, 17).Id).IsEqualTo(Blocks.Sand)
                .Because($"x {x} is within two blocks of the water's edge at x 14");
        foreach (var x in new[] { 11, 7, 6 })
            await Assert.That(world.GetBlock(x, 7, 17).Id).IsEqualTo(Blocks.Grass)
                .Because($"x {x} is further than two blocks from any water, whatever the ring");
    }

    /// <summary>Low ground the ring stops short of leaves the water standing against air, and the finding
    /// says that it is a wall and what to widen.</summary>
    [Test]
    public async Task A_basin_whose_ring_stops_short_of_low_ground_stands_as_a_wall_and_says_so()
    {
        var (world, top) = Hollow();
        var report = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "wash", Shape = FluidShape.Basin, Points = [[14, 14], [20, 14], [20, 26], [14, 26]],
            Level = 6, Shore = 0, Edge = 0, Seed = 5,
        }]));

        var wall = report.Declines.Single(finding => finding.Rule == DressingRules.DryEdge);
        await Assert.That(wall.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(wall.Message).Contains("wash");
        await Assert.That(wall.Message).Contains("open columns of ground");
        await Assert.That(world.GetBlock(17, 6, 17).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(world.GetBlock(23, 6, 17).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A trench dug along z 10, x 10..14, down to a floor at y4: the ground is air from y5 up.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) Trench()
    {
        var (world, top) = Plateau();
        for (var x = 10; x <= 14; x++)
        {
            for (var y = 5; y <= 7; y++) world.SetBlock(x, y, 10, Blocks.Air);
            top[(x, 10)] = 5;
        }
        return (world, top);
    }

    /// <summary><b>The water the modifier stack made fills each wet column to its own surface.</b> The surface is
    /// the height the water stands under, so a surface of 7 fills the courses from the ground up to y6; a column
    /// whose ground stands at the surface or above is dry however the map lists it.</summary>
    [Test]
    public async Task Water_the_stack_made_fills_each_wet_column_up_to_its_own_surface()
    {
        var (world, top) = Trench();
        var water = new Dictionary<(int X, int Z), int>
        {
            [(10, 10)] = 7, [(11, 10)] = 7, [(12, 10)] = 6, [(13, 10)] = 6, [(14, 10)] = 6,
            [(20, 10)] = 7,
        };
        var tally = Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                                     StackWater: Stacked(water)));

        foreach (var x in new[] { 10, 11 })
        {
            await Assert.That(world.GetBlock(x, 6, 10).Id).IsEqualTo(Blocks.StationaryWater);
            await Assert.That(world.GetBlock(x, 5, 10).Id).IsEqualTo(Blocks.StationaryWater);
            await Assert.That(world.GetBlock(x, 7, 10).Id).IsEqualTo(Blocks.Air);
        }
        foreach (var x in new[] { 12, 13, 14 })
        {
            await Assert.That(world.GetBlock(x, 5, 10).Id).IsEqualTo(Blocks.StationaryWater);
            await Assert.That(world.GetBlock(x, 6, 10).Id).IsEqualTo(Blocks.Air);
        }
        await Assert.That(world.GetBlock(20, 7, 10).Id).IsEqualTo(Blocks.Grass)
            .Because("ground at the surface is the bank, not the bed");
        await Assert.That(tally.FluidCells).IsGreaterThanOrEqualTo(5);
    }

    [Test]
    public async Task Water_the_stack_made_lays_the_floor_it_covers_with_the_default_bank()
    {
        var (world, top) = Trench();
        var water = Enumerable.Range(10, 5).ToDictionary(x => (x, 10), _ => 7);
        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                      StackWater: Stacked(water)));

        foreach (var x in Enumerable.Range(10, 5))
            await Assert.That(new[] { Blocks.Gravel, Blocks.Dirt, Blocks.Sand }).Contains(world.GetBlock(x, 4, 10).Id);
    }

    /// <summary>The water a stack made, from each cell's surface, all of one body.</summary>
    private static StackedWater Stacked(IReadOnlyDictionary<(int X, int Z), int> surfaces, string body = "river",
                                        IReadOnlyDictionary<string, TerrainMaterial>? beds = null, int fallFloor = 0) =>
        new(surfaces.ToDictionary(cell => cell.Key, cell => new WetColumn(cell.Value, body)), beds, fallFloor);

    [Test]
    public async Task Water_the_stack_made_lies_on_the_bed_its_body_states_and_every_other_on_the_default_bank()
    {
        var (world, top) = Trench();
        var water = Enumerable.Range(10, 5).ToDictionary(x => (X: x, Z: 10), x => new WetColumn(7, x < 13 ? "stated" : "plain"));
        var beds = new Dictionary<string, TerrainMaterial> { ["stated"] = new SolidMaterial(Blocks.Clay) };
        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                      StackWater: new StackedWater(water, beds)));

        foreach (var x in new[] { 10, 11, 12 })
            await Assert.That(world.GetBlock(x, 4, 10).Id).IsEqualTo(Blocks.Clay).Because("the body states a bed");
        foreach (var x in new[] { 13, 14 })
            await Assert.That(new[] { Blocks.Gravel, Blocks.Dirt, Blocks.Sand }).Contains(world.GetBlock(x, 4, 10).Id);
    }

    /// <summary>A plateau with a channel cut along z 10 from its west edge, x 0..4, down to a floor at y4.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> SurfaceTop) EdgeChannel()
    {
        var (world, top) = Plateau();
        for (var x = 0; x <= 4; x++)
        {
            for (var y = 5; y <= 7; y++) world.SetBlock(x, y, 10, Blocks.Air);
            top[(x, 10)] = 5;
        }
        return (world, top);
    }

    private static Dictionary<(int X, int Z), int> ChannelWater() =>
        Enumerable.Range(0, 5).ToDictionary(x => (x, 10), _ => 7);

    [Test]
    public async Task Water_the_stack_made_beside_a_cell_with_no_ground_falls_down_past_it_to_the_floor()
    {
        var (world, top) = EdgeChannel();
        var record = Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                                   StackWater: Stacked(ChannelWater()))).Record!;

        for (var y = 0; y <= 6; y++)
        {
            await Assert.That(world.GetBlock(-1, y, 10)).IsEqualTo((Blocks.Water, 8)).Because($"y{y} of the fall past the lip");
            await Assert.That(record.BlockAt(-1, y, 10)?.Piece.Kind).IsEqualTo(PieceKinds.Fluid);
        }
        await Assert.That(world.GetBlock(-1, 7, 10).Id).IsEqualTo(Blocks.Air).Because("the fall starts at the surface block");
        await Assert.That(world.GetBlock(-1, 6, 9).Id).IsEqualTo(Blocks.Air).Because("only the column the water runs into falls");
        await Assert.That(world.GetBlock(-1, 6, 11).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Water_the_stack_made_inside_the_ground_pours_nowhere()
    {
        var (world, top) = Trench();
        var water = Enumerable.Range(10, 5).ToDictionary(x => (x, 10), _ => 7);
        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                      StackWater: Stacked(water)));

        var falling = 0;
        for (var x = -2; x < 42; x++)
        for (var z = -2; z < 42; z++)
        for (var y = 0; y < 12; y++)
            if (world.GetBlock(x, y, z).Id == Blocks.Water) falling++;
        await Assert.That(falling).IsEqualTo(0);
    }

    [Test]
    public async Task A_fall_stops_at_the_floor_it_is_given()
    {
        var (world, top) = EdgeChannel();
        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                      StackWater: Stacked(ChannelWater(), fallFloor: 3)));

        await Assert.That(world.GetBlock(-1, 3, 10).Id).IsEqualTo(Blocks.Water);
        await Assert.That(world.GetBlock(-1, 2, 10).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_fall_does_not_go_through_what_stands_in_its_way()
    {
        var (world, top) = EdgeChannel();
        world.SetBlock(-1, 3, 10, Blocks.Stone);
        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                      StackWater: Stacked(ChannelWater())));

        await Assert.That(world.GetBlock(-1, 4, 10).Id).IsEqualTo(Blocks.Water);
        await Assert.That(world.GetBlock(-1, 3, 10).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(world.GetBlock(-1, 2, 10).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_board_with_no_water_from_the_stack_is_dressed_as_before()
    {
        var (world, top) = Trench();
        var tally = Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, Fold.None,
                                                                     StackWater: Stacked(new Dictionary<(int X, int Z), int>())));

        await Assert.That(tally.FluidCells).IsEqualTo(0);
        await Assert.That(world.GetBlock(10, 5, 10).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_channel_over_a_void_leaves_the_void_alone()
    {
        // A column the surface map does not carry is a hole the terrain left, and water fills a bed cut into
        // ground — not one hung across a gap. The cell is skipped rather than floored with water.
        var (world, top) = Plateau();
        top.Remove((20, 20));
        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5,
        }]));

        for (var y = 0; y <= 20; y++)
            await Assert.That(world.GetBlock(20, y, 20).Id).IsNotEqualTo(Blocks.StationaryWater);
    }

    [Test]
    public async Task Water_does_not_eat_what_the_map_is_played_through()
    {
        // A monument's wool on a column the channel crosses. Water has no more claim on a stamp than a path does.
        var (world, top) = Plateau();
        world.SetBlock(20, 7, 20, Blocks.Wool, 14);

        Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[4, 20], [35, 20]], Radius = 4, Depth = 3, Seed = 5,
        }]));

        await Assert.That(world.GetBlock(20, 7, 20).Id).IsEqualTo(Blocks.Wool);
    }

    [Test]
    public async Task A_channel_is_mirrored_as_a_whole_route_for_every_team()
    {
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top, [new FluidProp
        {
            Id = "w", Points = [[6, 6], [20, 14], [30, 8]], Radius = 3, Depth = 3, Seed = 5,
        }], symmetry: "rot_180"));

        await Assert.That(tally.FluidCells).IsGreaterThan(80);
        var wet = top.Keys.Where(cell => world.GetBlock(cell.X, 7, cell.Z).Id == Blocks.StationaryWater).ToHashSet();
        var unmirrored = wet.Count(cell => !wet.Contains((-cell.X - 1, -cell.Z - 1)));
        await Assert.That(unmirrored).IsEqualTo(0);
    }

    /// <summary><b>A cell and its image grow the same thing.</b> Every field the overlay reads is a function
    /// of position, so read at the cell itself a meadow comes out thick for one team and thin for the other
    /// and a fern stands on one side of a board with bare ground on its mirror. The fields are read at the
    /// orbit's representative instead, the way a terrain pattern is, so the fold decides once.
    ///
    /// <para>The area is drawn over one half and its image covers the other, which is how a board states one:
    /// the two halves are grown by two turns of the placement loop, not by one pass over a symmetric ring.</para>
    /// </summary>
    [Test]
    public async Task Cover_grows_the_same_plant_at_a_cell_and_at_its_image()
    {
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top,
            [new FloraProp
            {
                Id = "f", Points = [[-40, -40], [40, -40], [40, 0], [-40, 0]],
                Spec = new FloraSpec(Coverage: 0.6, TallShare: 0.2), Seed = 7,
            }], symmetry: "rot_180"));

        // Both have to be there or the comparison below proves nothing: a board that grew nothing, or one
        // that grew the same block everywhere, matches its own image for the wrong reason.
        await Assert.That(tally.Plants).IsGreaterThan(500);
        await Assert.That(top.Keys.Count(cell => world.GetBlock(cell.X, 8, cell.Z).Id == Blocks.Air))
            .IsGreaterThan(500);

        var differ = top.Keys.Count(cell =>
            world.GetBlock(cell.X, 8, cell.Z) != world.GetBlock(-cell.X - 1, 8, -cell.Z - 1)
            || world.GetBlock(cell.X, 9, cell.Z) != world.GetBlock(-cell.X - 1, 9, -cell.Z - 1));
        await Assert.That(differ).IsEqualTo(0);
    }

    // ── areas of cover ─────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task Cover_grows_inside_the_drawn_area_and_stops_at_its_edge()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = [[4, 4], [16, 4], [16, 16], [4, 16]], Spec = new FloraSpec(Coverage: 1.0), Seed = 7 }]));

        await Assert.That(tally.Plants).IsGreaterThan(50);
        await Assert.That(Placed(world, [(10, 10)], 8, 9)).IsNotEmpty();      // inside
        await Assert.That(Placed(world, [(30, 30), (2, 2), (25, 10)], 8, 9)).IsEmpty();   // outside
    }

    /// <summary><b>Coverage is the share of the ground that grows, scattered over the whole area.</b> A thin
    /// cover reads as tufts everywhere rather than one shrinking patch: on every seed the grown cells come within
    /// a few points of the share, and every tile of the area carries some.</summary>
    [Test]
    [Arguments(0.3)]
    [Arguments(0.1)]
    public async Task Coverage_is_a_share_of_the_ground_scattered_over_the_whole_area(double coverage)
    {
        const int side = 30, tile = 10;
        for (uint seed = 1; seed <= 8; seed++)
        {
            var (world, top) = Plateau(side);
            Decorator.Decorate(world, Context(top,
                [new FloraProp { Id = "f", Points = [[0, 0], [side, 0], [side, side], [0, side]], Spec = new FloraSpec(Coverage: coverage), Seed = seed }]));
            var grown = top.Keys.Where(cell => world.GetBlock(cell.X, 8, cell.Z).Id != Blocks.Air).ToList();

            await Assert.That(grown.Count / (double)(side * side)).IsBetween(coverage - 0.06, coverage + 0.06);
            await Assert.That(grown.Select(cell => (cell.X / tile, cell.Z / tile)).Distinct().Count())
                .IsEqualTo(side / tile * (side / tile));
        }
    }

    [Test]
    public async Task The_paint_underneath_is_what_decides_whether_cover_grows()
    {
        var lush = Plateau(20, Blocks.Grass);
        var paved = Plateau(20, Blocks.QuartzBlock);
        var area = new FloraProp { Id = "f", Points = AreaOver(20), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 };

        await Assert.That(Decorator.Decorate(lush.World, Context(lush.SurfaceTop, [area])).Plants).IsGreaterThan(50);
        await Assert.That(Decorator.Decorate(paved.World, Context(paved.SurfaceTop, [area])).Plants).IsEqualTo(0);
    }

    [Test]
    public async Task A_two_block_plant_is_placed_as_a_pair_with_its_top_half_flagged()
    {
        // Without the upper-half flag a double plant drops as an item on the first block update.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0, TallShare: 1.0, FlowerShare: 0), Seed = 7 }]));

        var tall = Placed(world, top.Keys, 8, 8).Where(b => b.Id == DressingPalette.DoublePlant).ToList();
        await Assert.That(tall).IsNotEmpty();
        foreach (var stem in tall.Take(20))
            await Assert.That(world.GetBlock(stem.X, stem.Y + 1, stem.Z))
                .IsEqualTo((DressingPalette.DoublePlant, DressingPalette.DoublePlantUpper));
    }

    // ── what must be left bare ─────────────────────────────────────────────────────────────────────
    [Test]
    public async Task Nothing_is_placed_on_ground_the_map_is_played_through()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top,
        [
            new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5 },
            new BoulderProp { Id = "b", X = 20, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 3 } },
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 },
        ], keptClear: (x, z) => Math.Abs(x - 20) < 8 && Math.Abs(z - 20) < 8 ? KeepOut.Structure : null,
           region: Kept((x, z) => Math.Abs(x - 20) < 8 && Math.Abs(z - 20) < 8)));

        await Assert.That(tally.Trees).IsEqualTo(0);
        await Assert.That(tally.Boulders).IsEqualTo(0);
        await Assert.That(Placed(world, [(20, 20), (16, 18)], 8, 40)).IsEmpty();
    }

    [Test]
    public async Task A_tree_may_lean_its_crown_over_a_drop()
    {
        // What a prop *rests* on needs ground; what it merely occupies does not, or no tree could grow within
        // a crown's reach of a shoreline or an island edge.
        var stand = new TreeProp { Id = "t", X = 7, Z = 7, Seed = 5, Style = new TreeStyle { Species = "oak" } };
        var (edge, edgeTop) = Plateau(14);

        await Assert.That(Decorator.Decorate(edge, Context(edgeTop, [stand])).Trees).IsEqualTo(1);
    }

    [Test]
    public async Task A_trees_crown_may_overhang_something_protected_but_its_trunk_may_not_root_in_it()
    {
        // Protection is decided on the same footprint ground and occupancy are: the cells a tree
        // actually rests on, not the whole volume a tall crown happens to pass over. A trunk on a monument is
        // the fault; a canopy reaching over one at height is not — a hand-built map's trees overhang its
        // structures too, and testing the whole volume would make a tree taller by refusing to build it: a
        // wider crown claims more protected columns the taller it grows, which silently empties a forest.
        var stand = new TreeProp { Id = "t", X = 10, Z = 10, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 20 } };

        var (open, openTop) = Plateau(20);
        await Assert.That(Decorator.Decorate(open, Context(openTop, [stand])).Trees).IsEqualTo(1);

        // Everything but a small core around the trunk is protected, so the crown necessarily overhangs it —
        // and the tree still stands, because its trunk never leaves the unprotected core.
        var (overhung, overhungTop) = Plateau(20);
        var overhanging = Decorator.Decorate(overhung, Context(overhungTop, [stand],
            region: Kept((x, z) => x is < 9 or > 11 || z is < 9 or > 11)));
        await Assert.That(overhanging.Trees).IsEqualTo(1);

        // But a trunk asked to root on the protected column itself is still refused.
        var (rooted, rootedTop) = Plateau(20);
        var onProtection = Decorator.Decorate(rooted, Context(rootedTop, [stand],
            region: Kept((x, z) => x == 10 && z == 10)));
        await Assert.That(onProtection.Trees).IsEqualTo(0);
    }

    // ── nothing stands inside anything else ──────────────────────────────────────────────────
    [Test]
    public async Task A_tree_does_not_root_where_a_building_already_stands()
    {
        // The building is placed first, so its cells are already claimed by the time the tree is considered.
        // The pass refuses the whole tree rather than skipping only the individual wood/leaf cells that land on a
        // non-air block, which would let the rest of the tree stand half inside the walls.
        var (world, top) = Plateau();
        var house = new HouseProp { Id = "h", Wings = [new AuthoredWing([[16, 16], [24, 24]])], Style = new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.Air,
            },
        } };
        var tree = new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } };

        var tally = Decorator.Decorate(world, Context(top, [house, tree]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(tally.Trees).IsEqualTo(0);
        var logsInsideTheHouse = Placed(world, [(20, 20)], 8, 20).Where(b => b.Id == Blocks.Log);
        await Assert.That(logsInsideTheHouse).IsEmpty();
    }

    [Test]
    public async Task A_house_on_a_hillside_carves_the_slope_out_of_its_rooms()
    {
        // A building seats on the lowest column of its footprint, so a relief mark running through it used
        // to stand inside the rooms: the stamper deliberately never cuts terrain, and nothing else did
        // either. The building wins the ground it was drawn on (the author's ruling) — the slope inside the
        // footprint is carved to air down to the floor, and the hill outside the walls keeps its height.
        // Four courses of mound, which is a slope this building may stand on: past its own height the site
        // is refused instead (`DR-SLOPE`), and a fixture that buried the house would be testing the carve
        // on a placement the pass does not make.
        var (world, top) = Plateau();
        for (var x = 16; x <= 30; x++)
        for (var z = 16; z <= 24; z++)
        {
            for (var y = 8; y <= 11; y++) world.SetBlock(x, y, z, Blocks.Stone);
            top[(x, z)] = 12;
        }

        var tally = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[14, 14], [26, 26]])], Style = new HouseStyle
            {
                Doorway = new Doorway
                {
                    Door = DoorMaterial.Air,
                },
            } }]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        // Standing, and the carve — four courses, one past the settle depth — reported as the one complaint.
        var dug = tally.Declines.Single();
        await Assert.That(dug.Rule).IsEqualTo(DressingRules.SiteDug);
        await Assert.That(dug.Message).Contains("4 blocks deep");
        // The mound is gone from the interior: the column that stood four courses over the floor is open air.
        for (var y = 9; y <= 11; y++)
            await Assert.That(world.GetBlock(20, y, 20).Id).IsEqualTo(Blocks.Air);
        // The floor still owns its course under the carve, and the hill outside the footprint is untouched.
        await Assert.That(world.GetBlock(20, 7, 20).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(28, 11, 18).Id).IsEqualTo(Blocks.Stone);
    }

    [Test]
    public async Task A_house_under_the_footprint_floor_is_refused_and_a_five_by_five_stands()
    {
        // Eight of fourteen corpus-run houses came out four blocks deep — a wall with a roof. The floor is
        // 5×5 on the plan's box (DR-SIZE); exactly at the floor stands.
        var (world, top) = Plateau();
        var shallow = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 10], [19, 13]])], Style = new HouseStyle
            {
                Doorway = new Doorway { Door = DoorMaterial.Air },
            } }]));
        await Assert.That(shallow.Houses).IsEqualTo(0);
        await Assert.That(shallow.Declines.Single().Rule).IsEqualTo(DressingRules.FootprintFloor);

        var (world2, top2) = Plateau();
        var atFloor = Decorator.Decorate(world2, Context(top2,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 10], [14, 14]])], Style = new HouseStyle
            {
                Doorway = new Doorway { Door = DoorMaterial.Air },
            } }]));
        await Assert.That(atFloor.Houses).IsEqualTo(1);
    }

    /// <summary><b>A house dug into a pit says how deep it dug, past the depth a house settles by.</b> It
    /// seats one course under the lowest column of its footprint and clears every other column down to that
    /// floor, so one low cell takes its depth out of the whole plan — too shallow for <c>DR-SLOPE</c> to
    /// refuse. A carve of <see cref="DressingLimits.SettleDepth"/> is silent and one block more is the
    /// complaint carrying it.</summary>
    [Test]
    [Arguments(DressingLimits.SettleDepth, false)]
    [Arguments(DressingLimits.SettleDepth + 1, true)]
    public async Task A_house_seated_in_a_pit_reports_the_ground_it_dug_out_past_the_settle_depth(int pitDepth, bool reported)
    {
        var (world, top) = Plateau();
        for (var y = 8 - pitDepth; y < 8; y++) world.SetBlock(12, y, 18, Blocks.Air);
        top[(12, 18)] = 8 - pitDepth;

        var tally = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [20, 24]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(world.GetBlock(15, 7, 20).Id).IsEqualTo(Blocks.Air)
            .Because("the carve took the pit's depth out of a column the pit never touched");
        var dug = tally.Declines.Where(finding => finding.Rule == DressingRules.SiteDug).ToList();
        if (!reported)
        {
            await Assert.That(dug).IsEmpty().Because("a carve up to the settle depth is a house settling into a slope");
            return;
        }
        await Assert.That(dug.Count).IsEqualTo(1);
        await Assert.That(dug[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(dug[0].Message).Contains($"{pitDepth} blocks deep at (10, 16), more than 3 blocks, with its floor at y{7 - pitDepth}");
    }

    /// <summary>On level ground the seat's own course down removes nothing, and nothing is reported.</summary>
    [Test]
    public async Task A_house_on_level_ground_digs_nothing()
    {
        var (flat, flatTop) = Plateau();
        var level = Decorator.Decorate(flat, Context(flatTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [20, 24]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));
        await Assert.That(level.Declines.Where(finding => finding.Rule == DressingRules.SiteDug)).IsEmpty();
    }

    [Test]
    public async Task A_house_on_ground_that_rises_past_its_own_walls_is_refused()
    {
        // The failure this rule closes, found on `pgm-studio-mapgen`'s `opus5-ravensmere`: a house sited on
        // a hillside seats on the LOWEST column of its footprint and the terrain over that floor is carved
        // out of it, so a site with more relief across it than the building is tall builds a house nobody
        // can see — its uphill wall is below the ground beside it. Sinking into a slope is the seating rule
        // working; disappearing into one is a site that was never level enough.
        var (hill, hillTop) = Plateau();
        for (var z = 0; z < 40; z++)
        for (var x = 0; x < 40; x++)
        {
            var lift = 2 * Math.Max(0, x - 14);        // a bank climbing east, two courses a block
            for (var y = 8; y < 8 + lift; y++) hill.SetBlock(x, y, z, Blocks.Stone);
            hillTop[(x, z)] = 8 + lift;
        }

        var buried = Decorator.Decorate(hill, Context(hillTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [20, 24]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));
        await Assert.That(buried.Houses).IsEqualTo(0);
        var drop = buried.Declines.Single();
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.SiteNotLevel);
        await Assert.That(drop.Message).Contains("rises 12 blocks across its footprint");

        // The same house on level ground stands: the rule is about the site, not about the building.
        var (flat, flatTop) = Plateau();
        var seated = Decorator.Decorate(flat, Context(flatTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [20, 24]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));
        await Assert.That(seated.Houses).IsEqualTo(1);
        await Assert.That(seated.Declines.Where(f => f.Rule == DressingRules.SiteNotLevel)).IsEmpty();
    }

    [Test]
    public async Task The_passage_is_measured_from_the_roof_and_not_from_the_wall()
    {
        // A `hall` with zero clear blocks on all four sides once eaves count must not pass. A roof oversails its wall by at least one
        // block whatever the style says (`HouseStamper.StampedCells`), and the blocks a player has to walk
        // under are the ones that were written — so the band is measured from what the building stamps.
        //
        // The island is tight on all four sides: x 5..23 and z 10..30, with a house at x 10..18, z 15..25.
        // The east flank is five clear of the WALL and four clear of the roof over it.
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 10; z <= 30; z++)
        for (var x = 5; x <= 23; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 7, z, Blocks.Grass);
            top[(x, z)] = 8;
        }

        var tight = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "hall", Wings = [new AuthoredWing([[10, 15], [18, 25]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));
        await Assert.That(tight.Houses).IsEqualTo(1);
        var tooTight = tight.Declines.Single();
        await Assert.That(tooTight.Rule).IsEqualTo(DressingRules.PassAround);
        await Assert.That(tooTight.Severity).IsEqualTo(Severity.Complaint)
            .Because("where a building stands is something an author moves, so the world keeps it");

        // The same house on a plateau that runs well past it on every side. The rule is about the ground
        // beside the building, so widening the ground is what answers it.
        var (wider, widerTop) = Plateau();
        var stands = Decorator.Decorate(wider, Context(widerTop,
            [new HouseProp { Id = "hall", Wings = [new AuthoredWing([[10, 15], [18, 25]])],
                             Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } } }]));
        await Assert.That(stands.Houses).IsEqualTo(1);
        await Assert.That(stands.Declines.Where(f => f.Rule == DressingRules.PassAround)).IsEmpty();
    }

    /// <summary>A house clear of both walls of a lane is corking it, however far the lane runs on ahead: the
    /// ground players arrive on is not a way round the thing blocking them. Every side is asked, so the lane
    /// no longer answers for the two flanks that have nothing beside them.</summary>
    [Test]
    public async Task A_house_in_the_middle_of_a_lane_is_complained_of_however_long_the_lane_is()
    {
        // A 15-block lane running the whole board, and an 11-block house in the middle of it: a block of
        // ground each side, and forty blocks of lane in front and behind.
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 80; z++)
        for (var x = 10; x < 25; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 7, z, Blocks.Grass);
            top[(x, z)] = 8;
        }
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } };

        var corking = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[12, 35], [22, 45]])], Style = style }]));

        await Assert.That(corking.Declines.Single().Rule).IsEqualTo(DressingRules.PassAround);
    }

    /// <summary>Against one wall of that lane the passage is what is left on the other side, and the number
    /// is the author’s eight measured from the roof — so a 15-block lane takes a building seven across
    /// including its eaves, and not eight.</summary>
    [Test]
    public async Task A_lane_takes_a_house_that_leaves_eight_beside_it_and_not_seven()
    {
        static (VoxelWorld, Dictionary<(int X, int Z), int>) Lane()
        {
            var world = new VoxelWorld();
            var top = new Dictionary<(int X, int Z), int>();
            for (var z = 0; z < 80; z++)
            for (var x = 10; x < 25; x++)
            {
                for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
                world.SetBlock(x, 7, z, Blocks.Grass);
                top[(x, z)] = 8;
            }
            return (world, top);
        }
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } };

        // Walls x 11..15, so the roof stamps x 10..16 against the lane’s west edge and leaves x 17..24 — eight.
        var (fits, fitsTop) = Lane();
        var stands = Decorator.Decorate(fits, Context(fitsTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[11, 35], [15, 41]])], Style = style }]));
        await Assert.That(stands.Houses).IsEqualTo(1);
        await Assert.That(stands.Declines).IsEmpty();

        // One block wider and the passage is seven.
        var (tight, tightTop) = Lane();
        var refused = Decorator.Decorate(tight, Context(tightTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[11, 35], [16, 41]])], Style = style }]));
        await Assert.That(refused.Declines.Single().Rule).IsEqualTo(DressingRules.PassAround);
    }

    [Test]
    public async Task A_house_that_corks_its_leg_is_complained_of_and_a_coast_house_is_not()
    {
        // The generation failure this rule closes: a house across the full width of a land leg, void on both
        // flanks — players would have to dig through the building to reach the other side. A side the ground
        // stops flush against is a coast a house may stand on, but not two facing each other, which is what
        // spanning a leg is.
        var leg = new VoxelWorld();
        var legTop = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 40; z++)
        for (var x = 10; x < 19; x++)   // a nine-wide leg running north-south, void either side
        {
            for (var y = 0; y < 7; y++) leg.SetBlock(x, y, z, Blocks.Stone);
            leg.SetBlock(x, 7, z, Blocks.Grass);
            legTop[(x, z)] = 8;
        }

        var corked = Decorator.Decorate(leg, Context(legTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [18, 24]])], Style = new HouseStyle
            {
                Doorway = new Doorway
                {
                    Door = DoorMaterial.Air,
                },
            } }]));
        var drop = corked.Declines.Single();
        await Assert.That(drop.Message).Contains("stands against the coast on two facing sides");
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.SpansTheLand);

        // The same house hugging a west coast: one flank is the edge and the other three keep the passage.
        var (coast, coastTop) = Plateau();
        for (var z = 0; z < 40; z++)
        for (var x = 0; x < 10; x++) coastTop.Remove((x, z));   // void west of x=10

        var seated = Decorator.Decorate(coast, Context(coastTop,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[10, 16], [18, 24]])], Style = new HouseStyle
            {
                Doorway = new Doorway
                {
                    Door = DoorMaterial.Air,
                },
            } }]));
        await Assert.That(seated.Houses).IsEqualTo(1);
        await Assert.That(seated.Declines).IsEmpty();
    }

    [Test]
    public async Task A_second_building_does_not_stand_where_the_first_one_does()
    {
        // Two authored rectangles that overlap are two buildings colliding, not one winning a race to write
        // the same blocks — the second is refused outright rather than raised through the first's walls.
        var (world, top) = Plateau();
        var first = new HouseProp { Id = "h1", Wings = [new AuthoredWing([[10, 10], [18, 18]])], Style = new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.Air,
            },
        } };
        var second = new HouseProp { Id = "h2", Wings = [new AuthoredWing([[14, 14], [22, 22]])], Style = new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.Air,
            },
        } };

        var tally = Decorator.Decorate(world, Context(top, [first, second]));

        await Assert.That(tally.Houses).IsEqualTo(1);
    }

    [Test]
    public async Task Two_buildings_collide_only_over_the_ring_and_no_spacing_past_it_is_crowded()
    {
        // A building holds what it stamps plus one block outward, and is *tested* on what it stamps, so two
        // that merely fail to overlap collide. Past that ring there is no gap that refuses: closer than the
        // passage plus the ring they are one block of buildings and the passage goes round the pair, and at
        // that reach each of them clears the passage on its own. The village street is the case.
        var open = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } };
        HouseProp At(string id, int minX, int maxX) =>
            new() { Id = id, Wings = [new AuthoredWing([[minX, 20], [maxX, 28]])], Style = open };

        // Overhang 1, so the first stamps x9…19 and the second x20…30 — adjacent, with nothing between them.
        var (world, top) = Plateau(60);
        var flush = Decorator.Decorate(world, Context(top, [At("h1", 10, 18), At("h2", 21, 29)]));
        await Assert.That(flush.Houses).IsEqualTo(1);
        var drop = flush.Declines.Single(d => d.SubjectIds.Contains("h2"));
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.GroundTaken);

        for (var apart = 3; apart <= 16; apart++)
        {
            var (field, fieldTop) = Plateau(60);
            var pair = Decorator.Decorate(field, Context(fieldTop, [At("h1", 10, 18), At("h2", 19 + apart, 27 + apart)]));
            await Assert.That(pair.Houses).IsEqualTo(2).Because($"{apart} blocks between the walls");
            await Assert.That(pair.Declines).IsEmpty().Because($"{apart} blocks between the walls");
        }
    }

    [Test]
    public async Task A_building_with_a_column_of_its_footprint_over_nothing_is_refused()
    {
        // A building seats on the lowest column its plan covers, so a footprint half on land would seat on
        // that half and hang off the rest. The refusal names the first bare column, which is what makes it
        // checkable against the board.
        var (world, top) = Plateau(size: 20);              // ground is x,z 0…19
        var house = new HouseProp
        {
            Id = "h",
            Wings = [new AuthoredWing([[15, 5], [23, 13]])],   // runs off the east edge
            Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
        };

        var tally = Decorator.Decorate(world, Context(top, [house]));

        await Assert.That(tally.Houses).IsEqualTo(0);
        var drop = tally.Declines.Single();
        await Assert.That(drop.Rule).IsEqualTo(DressingRules.NoGround);
        await Assert.That(drop.Message).Contains("(20, 5)");
    }

    [Test]
    public async Task Two_boulders_do_not_share_the_ground_they_rest_on()
    {
        // The first boulder claims its footprint; the second, anchored at the same spot, has nowhere of its
        // own to rest and is refused rather than merging into (or overwriting) the first rock.
        var (world, top) = Plateau();
        var first = new BoulderProp { Id = "b1", X = 20, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 3, Mossy = false } };
        var second = new BoulderProp { Id = "b2", X = 20, Z = 20, Seed = 11, Style = new BoulderStyle { Size = 3, Mossy = false } };

        var tally = Decorator.Decorate(world, Context(top, [first, second]));

        await Assert.That(tally.Boulders).IsEqualTo(1);
    }

    [Test]
    public async Task A_trees_canopy_may_still_overhang_a_building_it_does_not_root_in()
    {
        // Overlap is decided on the cells a prop *rests* on, the same footprint protection is decided on
        // — not on everything a tall crown happens to pass over. A trunk planted clear of a low building
        // still gets to spread its canopy over the roof, the way a real tree overhangs a shed beside it.
        var (world, top) = Plateau();
        var house = new HouseProp { Id = "h", Wings = [new AuthoredWing([[24, 16], [30, 24]])], Style = new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.Air,
            },
        } };
        var tree = new TreeProp { Id = "t", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 16 } };

        var tally = Decorator.Decorate(world, Context(top, [house, tree]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(tally.Trees).IsEqualTo(1);
    }

    // ── fairness ────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_prop_lands_identically_for_every_team()
    {
        // Fanning the *position* is not enough and this is the case that shows it: a rock whose lobe points
        // east must point west on the mirrored half, or the cover each team gets differs cell by cell.
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "b", X = 12, Z = 9, Seed = 3, Style = new BoulderStyle { Form = BoulderForm.Cairn, Size = 3, Mossy = false } }],
            symmetry: "rot_180"));

        await Assert.That(tally.Boulders).IsEqualTo(2);
        var unmirrored = top.Keys.Count(cell =>
            Solid(world, cell) != Solid(world, (-cell.X - 1, -cell.Z - 1)));
        await Assert.That(unmirrored).IsEqualTo(0);

        static bool Solid(VoxelWorld world, (int X, int Z) cell)
        {
            for (var y = 8; y < 20; y++) if (world.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air) return true;
            return false;
        }
    }

    /// <summary><b>A house and its image stand on the same columns, door included.</b> The front runs eleven
    /// blocks with its centre on a block, so a two-wide door has a spare block to place — taken from a hand,
    /// it lands on the image's matching column; taken from the low coordinate, it lands one block off on the
    /// turned or mirrored copy.</summary>
    [Test]
    [Arguments("rot_180")]
    [Arguments("mirror_x")]
    [Arguments("mirror_z")]
    public async Task A_house_and_its_image_stand_on_the_same_columns_including_the_door(string symmetry)
    {
        var (world, top) = Plateau(80, from: -40);
        var images = new Fold(symmetry);
        var tally = Decorator.Decorate(world, Context(top,
            [new HouseProp
            {
                Id = "h", Wings = [new AuthoredWing([[10, 16], [20, 24]])], Front = Side.North,
                Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
            }], symmetry: symmetry));

        await Assert.That(tally.Houses).IsEqualTo(2);
        var unmatched = top.Keys.Where(cell =>
            !Column(cell).SequenceEqual(Column(images.ImageCell(cell.X, cell.Z, 1)))).ToList();
        await Assert.That(unmatched).IsEmpty();

        IEnumerable<int> Column((int X, int Z) cell) =>
            Enumerable.Range(8, 20).Select(y => world.GetBlock(cell.X, y, cell.Z).Id);
    }

    [Test]
    public async Task A_path_is_mirrored_as_a_whole_route_rather_than_cell_by_cell()
    {
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top, [new StrokeProp
        {
            Id = "p", Points = [[6, 6], [20, 14], [30, 8]], Radius = 2, Seed = 5,
            Pave = new SolidMaterial(Blocks.Gravel),
        }], symmetry: "rot_180"));

        await Assert.That(tally.PathCells).IsGreaterThan(80);
        var paved = top.Keys.Where(cell => world.GetBlock(cell.X, 7, cell.Z).Id == Blocks.Gravel).ToHashSet();
        var unmirrored = paved.Count(cell => !paved.Contains((-cell.X - 1, -cell.Z - 1)));
        await Assert.That(unmirrored).IsEqualTo(0);
    }

    [Test]
    public async Task Without_symmetry_a_prop_is_placed_once()
    {
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "b", X = 12, Z = 9, Seed = 3, Style = new BoulderStyle { Size = 3 } }]));

        await Assert.That(tally.Boulders).IsEqualTo(1);
    }

    [Test]
    public async Task A_prop_is_decided_once_for_its_whole_orbit_not_once_per_image()
    {
        // Only one of the two mirrored sites is protected. A per-image "continue" would still raise the
        // other one, leaving a rock on one side of the board and nothing where its mirror should stand — the
        // exact asymmetry a mirrored map is not allowed to show. Deciding for the whole orbit drops both.
        var (world, top) = Plateau(80, from: -40);
        var tally = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "b", X = 12, Z = 9, Seed = 3, Style = new BoulderStyle { Size = 3 } }],
            keptClear: (x, z) => Math.Abs(x - 12) < 3 && Math.Abs(z - 9) < 3 ? KeepOut.Spawn : null,
            symmetry: "rot_180"));

        await Assert.That(tally.Boulders).IsEqualTo(0);
        await Assert.That(Placed(world, [(12, 9), (-13, -10)], 8, 20)).IsEmpty();
    }

    [Test]
    public async Task A_building_is_decided_once_for_its_whole_orbit_not_once_per_image()
    {
        // Same rule, the building's own version of it: an image whose ground is missing fails the whole orbit
        // rather than raising the building on one side of a mirrored map and leaving the other bare. Only the
        // rectangle the author actually drew loses its ground here — a per-image "continue" would still
        // have raised the mirrored copy on the far side of the map with nothing standing opposite it.
        var (world, top) = Plateau(80, from: -40);
        for (var x = 4; x <= 10; x++)
            for (var z = 4; z <= 8; z++)
                top.Remove((x, z));

        var tally = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h", Wings = [new AuthoredWing([[4, 4], [10, 8]])], Style = new HouseStyle
            {
                Doorway = new Doorway
                {
                    Door = DoorMaterial.Air,
                },
            } }],
            symmetry: "rot_180"));

        await Assert.That(tally.Houses).IsEqualTo(0);
        // Nothing raised at the mirrored site either — the far corner from (4,4)/(10,8) under a 180° turn.
        var raised = Placed(world, [(-10, -8), (-4, -4), (-7, -6)], 8, 40);
        await Assert.That(raised).IsEmpty();
    }

    // ── determinism & the wire format ──────────────────────────────────────────────────────────────
    [Test]
    public async Task The_same_props_dress_the_same_world_the_same_way()
    {
        PlacedProp[] props =
        [
            new StrokeProp { Id = "p", Points = [[4, 20], [35, 20]], Radius = 2, Style = StrokeStyle.Worn, Seed = 5, Pave = new SolidMaterial(Blocks.Gravel) },
            new TreeProp { Id = "t", X = 12, Z = 12, Seed = 5 },
            new BoulderProp { Id = "b", X = 28, Z = 28, Seed = 3 },
            new FloraProp { Id = "f", Points = AreaOver(40), Spec = new FloraSpec(), Seed = 7 },
        ];

        var first = Plateau();
        var again = Plateau();
        var (oneRecord, twoRecord) = (new WorldProvenance(), new WorldProvenance());
        var one = Decorator.Decorate(first.World, Context(first.SurfaceTop, props), oneRecord);
        var two = Decorator.Decorate(again.World, Context(again.SurfaceTop, props), twoRecord);

        // The counts, then the claims by value — the report holds lists now, and a record comparison over
        // those is reference equality, which would pass for two runs that agreed about nothing.
        await Assert.That(one with { Owners = null, Record = null, Stamped = null, Clipped = null })
            .IsEqualTo(two with { Owners = null, Record = null, Stamped = null, Clipped = null });
        await Assert.That(one.WholeStamps.SelectMany(stamp => stamp.Blocks))
            .IsEquivalentTo(two.WholeStamps.SelectMany(stamp => stamp.Blocks), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(one.TreeOutlines.SelectMany(tree => tree.Blocks))
            .IsEquivalentTo(two.TreeOutlines.SelectMany(tree => tree.Blocks));
        await Assert.That(oneRecord.BlocksOf(new PieceId(PieceKinds.Stroke, "p", 0)))
            .IsEquivalentTo(twoRecord.BlocksOf(new PieceId(PieceKinds.Stroke, "p", 0)));
        await Assert.That(one.Placements.Select(claim => (claim.Piece, claim.Cells.Count)))
            .IsEquivalentTo(two.Placements.Select(claim => (claim.Piece, claim.Cells.Count)));
        await Assert.That(one.Placements.SelectMany(claim => claim.Cells))
            .IsEquivalentTo(two.Placements.SelectMany(claim => claim.Cells));
        await Assert.That(Placed(first.World, first.SurfaceTop.Keys, 1, 40))
            .IsEquivalentTo(Placed(again.World, again.SurfaceTop.Keys, 1, 40));
    }

    [Test]
    public async Task Every_kind_of_prop_round_trips_through_its_json()
    {
        // One list holds four different shapes of thing, so the discriminator is what makes the wire format
        // readable at all — and a prop that lost its kind on the way back would be silently dropped.
        var doc = new DressingDoc
        {
            Props =
            [
                new StrokeProp { Id = "p", Points = [[1, 2], [3, 4]], Radius = 4, Style = StrokeStyle.Rough, Seed = 5,
                               Pave = new CellMaterial(5, 3, 100, 0, [new SolidMaterial(4), new SolidMaterial(13)]) },
                new TreeProp { Id = "t", X = 5, Z = 6, Seed = 9, Style = new TreeStyle { Species = "birch", Height = 22 } },
                new BoulderProp { Id = "b", X = 7, Z = 8, Seed = 11, Style = new BoulderStyle { Form = BoulderForm.Cairn, Size = 4 } },
                new FloraProp { Id = "f", Points = [[0, 0], [8, 0], [8, 8]], Spec = new FloraSpec(Coverage: 0.9), Seed = 13 },
            ],
        };

        var back = DressingJson.Deserialize(DressingJson.Serialize(doc));

        await Assert.That(back.Props.Select(prop => prop.GetType().Name))
            .IsEquivalentTo(doc.Props.Select(prop => prop.GetType().Name));
        await Assert.That(((StrokeProp)back.Props[0]).Style).IsEqualTo(StrokeStyle.Rough);
        await Assert.That(((StrokeProp)back.Props[0]).Pave).IsEqualTo(((StrokeProp)doc.Props[0]).Pave);
        await Assert.That(((TreeProp)back.Props[1]).Style.Species).IsEqualTo("birch");
        await Assert.That(((BoulderProp)back.Props[2]).Style.Form).IsEqualTo(BoulderForm.Cairn);
        await Assert.That(((FloraProp)back.Props[3]).Spec.Coverage).IsEqualTo(0.9);
    }

    // ── a path and a rock are finished with a material, like everything else ──────────────────────────
    /// <summary>A boulder's material is resolved in the boulder's <em>own</em> frame — offsets from its anchor,
    /// before it knows where on the map it goes. That is what makes a mirrored pair the same rock: resolving
    /// against map coordinates would give two teams the same shape in different colours, which is the thing the
    /// whole fan exists to prevent.</summary>
    [Test]
    public async Task A_mirrored_pair_of_patterned_rocks_are_the_same_rock()
    {
        var (world, top) = Plateau(80, from: -40);
        var rock = new CellMaterial(9, 3, 100, 0,
            [new SolidMaterial(Blocks.Gravel), new SolidMaterial(Blocks.Cobblestone), new SolidMaterial(Blocks.Sand)]);
        var tally = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "b", X = 12, Z = 9, Seed = 3, Style = new BoulderStyle { Size = 3, Mossy = false, Rock = rock } }],
            symmetry: "rot_180"));

        await Assert.That(tally.Boulders).IsEqualTo(2);

        // The pattern actually varies over the rock — otherwise the comparison below would hold for a solid too.
        var first = Rock(world, 12, 9);
        await Assert.That(first.Select(cell => cell.Id).Distinct().Count()).IsGreaterThan(1);
        // The turn maps a cell to -x-1, -z-1, so the image stands on (-13, -10) with both its axes reversed.
        await Assert.That(Rock(world, -13, -10, turned: true)).IsEquivalentTo(first);
    }

    /// <summary>Depth on a rock is measured from the rock's own crust, not the map's surface, so a layer stack
    /// reads as a weathered skin over a core rather than as the terrain bands it names anywhere else.</summary>
    [Test]
    public async Task A_banded_rock_weathers_its_crust_and_not_the_ground_it_sits_in()
    {
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new BoulderProp { Id = "b", X = 20, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 3, Mossy = false, Rock = new BandedMaterial(new BandStack([
                new Band(new SolidMaterial(Blocks.Cobblestone), 1),
                new Band(new SolidMaterial(Blocks.Stone), 1)])) } }]));

        var column = Column(world, 20, 20);
        await Assert.That(column.Count).IsGreaterThanOrEqualTo(2);
        await Assert.That(column[^1].Id).IsEqualTo(Blocks.Cobblestone);      // the crust, one course
        await Assert.That(column[^2].Id).IsEqualTo(Blocks.Stone);            // the core under it
    }

    /// <summary>A boulder that stored one block, from before a rock was a material, keeps that block. A silent
    /// repaint on the next export is worse than a refusal, because nothing says it happened.</summary>
    [Test]
    public async Task A_boulder_written_before_the_rock_material_keeps_the_block_it_named()
    {
        var prop = (BoulderProp)DressingJson.DeserializeProp(
            "{\"kind\":\"boulder\",\"id\":\"b\",\"x\":1,\"z\":2,\"blockId\":4,\"blockData\":3}")!;
        await Assert.That(prop.Style.Rock).IsEqualTo((TerrainMaterial)new SolidMaterial(4, 3));
    }

    /// <summary>A cobbled stroke stored its blocks and a style that tiled them over a jittered grid. The style
    /// is gone — the tiling is what the cell pattern does — so the stored one becomes that pattern, over the
    /// same grid it was already tiled by, and its style falls back to the band it always paved.</summary>
    [Test]
    public async Task A_cobbled_stroke_written_before_the_pave_material_keeps_its_tiling()
    {
        var prop = (StrokeProp)DressingJson.DeserializeProp(
            "{\"kind\":\"stroke\",\"id\":\"p\",\"seed\":5,\"style\":\"cobble\","
            + "\"blocks\":[{\"id\":4,\"data\":0},{\"id\":13,\"data\":0}]}")!;

        await Assert.That(prop.Style).IsEqualTo(StrokeStyle.Solid);
        await Assert.That(prop.Pave).IsEqualTo((TerrainMaterial)new CellMaterial(34, 3, 100, 0,
            [new SolidMaterial(4), new SolidMaterial(13)]));

        // A stroke of any other style spent only its first block, so that is the solid it becomes.
        var plain = (StrokeProp)DressingJson.DeserializeProp(
            "{\"kind\":\"stroke\",\"id\":\"p\",\"seed\":5,\"blocks\":[{\"id\":13,\"data\":0}]}")!;
        await Assert.That(plain.Pave).IsEqualTo((TerrainMaterial)new SolidMaterial(13));
    }

    // The part of one column standing above the plateau's surface, bottom-up — the half of a boulder that is
    // the boulder rather than the ground it is set into, and so the half a block id identifies unambiguously.
    private static List<(int Id, int Data)> Column(VoxelWorld world, int x, int z)
    {
        var column = new List<(int Id, int Data)>();
        for (var y = 8; y <= 20; y++)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id != Blocks.Air) column.Add((id, data));
        }
        return column;
    }

    /// <summary>A whole rock as its blocks against their offsets from its own anchor. Two images of one boulder
    /// have to agree on exactly this, and comparing two positions on the map cannot say it —
    /// <paramref name="turned"/> reads an image the half-turn reversed both axes of.</summary>
    private static List<(int X, int Y, int Z, int Id, int Data)> Rock(
        VoxelWorld world, int anchorX, int anchorZ, bool turned = false)
    {
        var facing = turned ? -1 : 1;
        var cells = new List<(int, int, int, int, int)>();
        for (var dx = -6; dx <= 6; dx++)
        for (var dz = -6; dz <= 6; dz++)
        for (var y = 8; y <= 20; y++)
        {
            var (id, data) = world.GetBlock(anchorX + dx, y, anchorZ + dz);
            if (id != Blocks.Air) cells.Add((dx * facing, y, dz * facing, id, data));
        }
        return cells;
    }

    // ── knobs out of range ─────────────────────────────────────────────────────────────────────────
    /// <summary>A prop's cost is superlinear in its reach, so an out-of-range height is not a strange picture
    /// but a build that never returns. The bounded reading is what every builder and preview uses, and it
    /// holds whatever the stored value says.</summary>
    [Test]
    public async Task A_tree_height_outside_its_range_is_held_to_the_range()
    {
        await Assert.That(new TreeProp { Style = new TreeStyle { Height = 999 } }.Style.Reach).IsEqualTo(40);

        // and the other way: a height below its range is lifted rather than left to build nothing
        await Assert.That(new TreeProp { Style = new TreeStyle { Height = -10 } }.Style.Reach).IsEqualTo(5);
    }

    [Test]
    public async Task A_boulder_size_outside_its_range_is_held_to_the_range()
    {
        await Assert.That(new BoulderProp { Style = new BoulderStyle { Size = 999 } }.Style.Reach).IsEqualTo(10);
        await Assert.That(new BoulderProp { Style = new BoulderStyle { Size = 0 } }.Style.Reach).IsEqualTo(2);
    }

    [Test]
    public async Task A_tree_stored_with_an_absurd_height_still_builds_a_tree()
    {
        // The bound is not merely arithmetic: the pass has to finish and place wood on the plateau it was
        // given, which is what a runaway reach did not do.
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [new TreeProp { X = 20, Z = 20, Seed = 3, Style = new TreeStyle { Height = 999 } }]));

        var logs = Placed(world, top.Keys, 8, 60).Where(block => block.Id == Blocks.Log).ToList();
        await Assert.That(logs).IsNotEmpty().Because("a bounded tree is still a tree");
    }

    /// <summary>
    /// <b>Every drop the pass makes says the same thing about itself.</b> A decline is what tells a caller
    /// reading a 2xx that a piece of what they posted is not in the world — so a site that raised a complaint
    /// instead would leave that prop looking as though it had been placed, with only a remark beside it. The
    /// board here trips five different rules at once so the check is over the pass rather than over one of
    /// its branches.
    /// </summary>
    [Test]
    public async Task Every_drop_the_pass_makes_is_a_decline()
    {
        var (world, top) = Plateau(60);
        var dropped = Decorator.Decorate(world, Context(top,
        [
            // no ground under it at all
            new TreeProp { Id = "t-void", X = 400, Z = 400, Seed = 1, Style = new TreeStyle { Species = "oak", Height = 8 } },
            // a footprint under the floor
            new HouseProp { Id = "h-thin", Wings = [new AuthoredWing([[4, 4], [7, 6]])] },
            // two buildings over one cell: the second loses the ground
            new HouseProp { Id = "h-first", Wings = [new AuthoredWing([[20, 20], [32, 32]])] },
            new HouseProp { Id = "h-second", Wings = [new AuthoredWing([[26, 26], [38, 38]])] },
        ]));

        await Assert.That(dropped.Declines).IsNotEmpty();
        await Assert.That(dropped.Declines.Where(finding => finding.Severity != Severity.Decline)
            .Select(finding => $"{finding.Rule} ({finding.Message})")).IsEmpty();
    }

    // ── OB19 — a goal's clearance turns a placed prop away ─────────────────────────────────────────────

    /// <summary>
    /// <b>A tree in a goal's clearance is declined, not refused.</b> A goal is what the map is for, so
    /// nothing may stand on the ground it is read against — and a prop is removable, so the pass drops it and
    /// the map still exports. The finding keeps <c>OB19</c> rather than a <c>DR-*</c>: the rule an author
    /// looks up is the one that names the goal, not the one that names the ground.
    /// </summary>
    [Test]
    public async Task A_tree_inside_a_goals_clearance_is_declined_under_OB19()
    {
        var (world, top) = Plateau(60);
        var dropped = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t-goal", X = 20, Z = 20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }],
            region: GoalAt20));

        await Assert.That(dropped.Trees).IsEqualTo(0);
        var decline = dropped.Declines.Single();
        await Assert.That(decline.Rule).IsEqualTo(ObjectiveRules.PropInClearance);
        await Assert.That(decline.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(decline.SubjectIds).IsEquivalentTo(new[] { "t-goal" });
        await Assert.That(decline.Message).Contains("treeOffGoal fails tree:t-goal#0");
    }

    /// <summary>A building is judged on the whole floor it stamps, so a footprint whose corner reaches the
    /// clearance goes even though its anchors sit outside it.</summary>
    [Test]
    public async Task A_building_whose_footprint_reaches_the_clearance_is_declined()
    {
        var (world, top) = Plateau(60);
        var dropped = Decorator.Decorate(world, Context(top,
            [new HouseProp { Id = "h-goal", Wings = [new AuthoredWing([[23, 23], [29, 29]])] }],
            goalClearance: ClearanceAt20));

        await Assert.That(dropped.Houses).IsEqualTo(0);
        await Assert.That(dropped.Declines.Single().Rule).IsEqualTo(ObjectiveRules.PropInClearance);
    }

    /// <summary>
    /// <b>The mirror counts.</b> A prop authored nowhere near a goal still stands beside one on the other
    /// half of the board, and the whole prop drops for it — a rock standing on one side and missing from the
    /// other is worse than neither. This is the reading the pass gets for free by fanning before it sites,
    /// and the reason the check belongs here rather than over the authored points.
    /// </summary>
    [Test]
    public async Task A_prop_whose_mirror_lands_in_the_clearance_is_declined_whole()
    {
        var (world, top) = Plateau(60, from: -30);
        var dropped = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t-mirror", X = -20, Z = -20, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } }],
            symmetry: "rot_180", region: GoalAt20));

        await Assert.That(dropped.Trees).IsEqualTo(0);
        await Assert.That(dropped.Declines.Single().SubjectIds).IsEquivalentTo(new[] { "t-mirror" });
    }

    /// <summary>Ground cover crosses a goal's ground freely: grass and flowers under a floating monument hide
    /// nothing and change nothing a player can reach. Only the tall kind turns away, at the narrower mask
    /// `AllowsCover` holds, and the placement clearance never sees a flora field at all.</summary>
    [Test]
    public async Task Ground_cover_crosses_a_goals_clearance()
    {
        var (world, top) = Plateau(60);
        var covered = Decorator.Decorate(world, Context(top,
            [new FloraProp { Id = "f1", Seed = 1, Points = [[16, 16], [24, 16], [24, 24], [16, 24]] }],
            goalClearance: ClearanceAt20));

        await Assert.That(covered.Declines).IsEmpty();
        await Assert.That(covered.Plants).IsGreaterThan(0);
    }


    /// <summary><b>The pass's order is the numbers the kinds declare.</b> A claim is recorded as it is placed,
    /// so the order this list comes back in <em>is</em> the order the groups ran in — and
    /// <see cref="PlacedProp.PlacementOrder"/> is what a reader of the finished board looks that order up in,
    /// to know that a tree may take ground a bed of flora covers and a bed of flora may not take a tree's.
    /// Resequence the pass without moving the numbers and this fails.</summary>
    [Test]
    public async Task Every_kind_is_placed_in_the_order_its_own_type_declares()
    {
        var (world, top) = Plateau(60);
        var tally = Decorator.Decorate(world, Context(top,
        [
            new FloraProp { Id = "f", Points = AreaOver(60), Spec = new FloraSpec(Coverage: 1.0), Seed = 7 },
            new TreeProp { Id = "t", X = 44, Z = 34, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } },
            new BoulderProp { Id = "b", X = 30, Z = 20, Seed = 3, Style = new BoulderStyle { Size = 1, Mossy = false } },
            new HouseProp
            {
                Id = "h", Wings = [new AuthoredWing([[12, 12], [20, 20]])],
                Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
            },
            new StrokeProp
            {
                Id = "p", Points = [[4, 48], [55, 48]], Radius = 2, Seed = 5, ClaimsGround = true,
                Pave = new SolidMaterial(Blocks.Gravel),
            },
            new FluidProp
            {
                Id = "w", Points = [[4, 54], [50, 54]], Radius = 3, Depth = 2, Seed = 5, Shore = 0,
                Bank = new SolidMaterial(Blocks.Sand),
            },
        ]));

        await Assert.That(tally.Declines).IsEmpty();
        var orders = tally.Placements
            .Select(claim => PlacedProp.PlacementOrderOf(claim.Piece.Kind)!.Value).ToList();

        await Assert.That(orders.Distinct().Count()).IsEqualTo(6)
            .Because("every kind has to land for the order between them to be pinned at all");
        for (var i = 1; i < orders.Count; i++)
            await Assert.That(orders[i]).IsGreaterThanOrEqualTo(orders[i - 1])
                .Because("the pass records a claim as it places it, so the list is its own run order");
    }
}

/// <summary>
/// A placement names its recipe; the document states each recipe once.
///
/// <para>What is placed is a position and what it is made of is a recipe, so a board carrying hundreds of trees
/// over a few dozen recipes stores the recipes and not the repetition. A document written before recipes had
/// names states them on every placement, and reading one forward is what names them: identical recipes collapse
/// onto one key and the placement is left carrying the key.</para>
/// </summary>
public sealed class PropRecipeTests
{
    private static string Tree(string species, int height, int x)
        => $$"""{"kind":"tree","id":"t{{x}}","x":{{x}},"z":0,"form":"template","species":"{{species}}","height":{{height}}}""";

    [Test]
    public async Task A_stored_board_of_repeated_trees_reads_as_the_few_recipes_it_always_was()
    {
        var placements = string.Join(",", [
            .. Enumerable.Range(0, 20).Select(i => Tree("oak", 10, i)),
            .. Enumerable.Range(20, 8).Select(i => Tree("birch", 14, i)),
            .. Enumerable.Range(28, 2).Select(i => Tree("oak", 18, i)),
        ]);
        var doc = DressingJson.Deserialize($$"""{"props":[{{placements}}]}""");

        await Assert.That(doc.Props.Count).IsEqualTo(30);
        await Assert.That(doc.Styles.Count).IsEqualTo(3);
        // The key is read off the recipe, so it says what it is rather than counting.
        await Assert.That(doc.Styles.Keys.Order()).IsEquivalentTo(new[] { "birch-14", "oak-10", "oak-18" });

        var trees = doc.Props.OfType<TreeProp>().ToList();
        await Assert.That(trees.Count(tree => tree.StyleKey == "oak-10")).IsEqualTo(20);
        await Assert.That(trees[0].Style.Species).IsEqualTo("oak");
        await Assert.That(trees[0].Style.Height).IsEqualTo(10);
        await Assert.That(trees[28].Style.Height).IsEqualTo(18);
    }

    [Test]
    public async Task Writing_a_document_built_in_code_names_its_recipes()
    {
        var oak = new TreeStyle { Species = "oak", Height = 10 };
        var doc = new DressingDoc
        {
            Props = [
                new TreeProp { Id = "a", X = 0, Z = 0, Style = oak },
                new TreeProp { Id = "b", X = 5, Z = 0, Style = oak },
                new BoulderProp { Id = "c", X = 9, Z = 0, Style = new BoulderStyle { Size = 6 } },
            ],
        };

        var back = DressingJson.Deserialize(DressingJson.Serialize(doc));
        await Assert.That(back.Styles.Count).IsEqualTo(2);
        await Assert.That(((TreeProp)back.Props[0]).StyleKey).IsEqualTo(((TreeProp)back.Props[1]).StyleKey);
        await Assert.That(((TreeProp)back.Props[1]).Style.Height).IsEqualTo(10);
        await Assert.That(((BoulderProp)back.Props[2]).Style.Size).IsEqualTo(6);
    }

    [Test]
    public async Task A_key_naming_no_recipe_is_refused_rather_than_built_as_something_else()
    {
        // A tree built as a stock oak because its recipe was dropped is a map that differs from the one the
        // author drew, and nothing downstream could tell.
        var fault = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            """{"props":[{"kind":"tree","id":"t","x":0,"z":0,"style":"maple-9"}],"styles":{}}"""));
        await Assert.That(fault!.Message).Contains("maple-9");
        await Assert.That(fault.Finding.Rule).IsEqualTo(DressingRules.UnreadableField);
    }

    [Test]
    public async Task A_recipe_of_the_wrong_kind_is_refused()
    {
        var fault = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            """
            {"props":[{"kind":"tree","id":"t","x":0,"z":0,"style":"rock"}],
             "styles":{"rock":{"kind":"boulder","size":4}}}
            """));
        await Assert.That(fault!.Message).Contains("boulder");
    }

    [Test]
    public async Task Two_recipes_that_read_the_same_way_are_still_two_recipes()
    {
        // A copied recipe is named for how many blocks it carries, so two different trees of the same size
        // collide: the second is numbered rather than quietly becoming the first.
        var doc = DressingJson.Deserialize("""
            {"props":[
              {"kind":"tree","id":"a","x":0,"z":0,"form":"copied","body":[[0,0,0,17,0],[0,1,0,18,0]],"cut":{"world":"w","x":0,"y":1,"z":0}},
              {"kind":"tree","id":"b","x":9,"z":0,"form":"copied","body":[[0,0,0,17,1],[0,1,0,18,1]],"cut":{"world":"w","x":9,"y":1,"z":0}}]}
            """);
        await Assert.That(doc.Styles.Count).IsEqualTo(2);
        await Assert.That(doc.Props.OfType<TreeProp>().Select(tree => tree.Style.BodyCells.First().Data))
            .IsEquivalentTo(new[] { 0, 1 });
    }
}
