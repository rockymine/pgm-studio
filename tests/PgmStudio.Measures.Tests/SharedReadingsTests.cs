using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>The readings several measures share, each with the places that ask it another way.</summary>
public sealed class SharedReadingsTests
{
    private static readonly PieceId House = new(PieceKinds.House, "hut", 0);
    private static readonly PieceId Tree = new(PieceKinds.Tree, "oak", 0);
    private static readonly PieceId Chest = new(PieceKinds.Chest, "red", 0);
    private static readonly PieceId Shape = new(PieceKinds.Shape, "land", 0);

    [Test]
    public async Task The_roof_over_a_cell_is_the_lowest_counted_block_over_its_course()
    {
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 14, 14, House, StampParts.Roof);
        record.Lay(0, 0, 12, 12, Tree);

        await Assert.That(Cover.Roof(record, 0, 9, 0)).IsEqualTo(new Roof(12, record.StackAt(0, 0)[2]));
        await Assert.That(Cover.Roof(record, 0, 12, 0)?.Course).IsEqualTo(14);
        await Assert.That(Cover.Roof(record, 0, 14, 0)).IsNull();
        await Assert.That(Cover.Roof(record, 0, 9, 0, held => held.Piece.Kind == PieceKinds.House)?.Course).IsEqualTo(14);
        await Assert.That(Cover.Roof(record, 1, 9, 1)).IsNull();
    }

    [Test]
    public async Task Another_pieces_roof_of_one_kind_is_looked_for_over_the_lowest_course_and_the_open_sky_over_the_top()
    {
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 10, 10, Chest);
        record.Lay(1, 0, 10, 13, Chest);
        record.Lay(1, 0, 14, 14, Tree);

        await Assert.That(Cover.Roofs(record, Chest, PieceKinds.Tree)).IsTrue();
        await Assert.That(Cover.Roofs(record, Chest, PieceKinds.House)).IsFalse();
        await Assert.That(Cover.Over(new Space(record), Chest)).IsEquivalentTo(new Dictionary<Column, int?> { [(0, 0)] = null, [(1, 0)] = 0 });
        await Assert.That(Cover.Over(new Space(record), Chest, piece => piece.Kind == PieceKinds.House)[(1, 0)]).IsNull();
    }

    [Test]
    [Arguments(0, true)]
    [Arguments(11, true)]
    [Arguments(12, false)]
    public async Task A_place_is_inside_a_house_under_its_own_roof_alone_and_within_reach_of_it(int over, bool inside)
    {
        var place = new WalkPlace(0, 0, 10);
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 9, 9, House, StampParts.HouseFoundation);
        var first = place.Y + Player.Height;
        record.Lay(0, 0, first + over, first + over, House, $"{StampParts.House}/{StampParts.Roof}");
        var ground = new WalkGround(new HashSet<WalkPlace> { place }, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 1, 1));

        await Assert.That(Cover.Inside(record, ground).ContainsKey(House)).IsEqualTo(inside);

        record.Lay(0, 0, first + over, first + over, Tree);
        await Assert.That(Cover.Inside(record, ground)).IsEmpty();
    }

    [Test]
    public async Task The_ground_of_a_column_has_a_top_a_standing_course_and_an_owner_and_no_piece_raises_it()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 4, Shape);
        record.Lay(0, 0, 8, 9, RecordFixtures.Ground);
        record.Lay(0, 0, 10, 12, Tree);
        record.Lay(1, 0, 3, 3, Tree);

        var ground = HeightDifference.Ground(record, 0, 0)!.Value;

        await Assert.That((ground.Top, ground.Standing, ground.Owner)).IsEqualTo((9, 10, RecordFixtures.Ground));
        await Assert.That(HeightDifference.Ground(record, 0, 0, below: 9)?.Top).IsEqualTo(8);
        await Assert.That(HeightDifference.GroundFoot(record, 0, 0)).IsEqualTo(8);
        await Assert.That(HeightDifference.GroundFoot(record, 0, 0, below: 6)).IsEqualTo(0);
        await Assert.That(HeightDifference.GroundFoot(record, 1, 0)).IsNull();
        await Assert.That(HeightDifference.Ground(record, 0, 0, below: 8)?.Owner).IsEqualTo(Shape);
        await Assert.That(HeightDifference.Ground(record, 0, 0, below: 0)).IsNull();
        await Assert.That(HeightDifference.Ground(record, 1, 0)).IsNull();
        await Assert.That((Extent.OfTheGround(record, 0, 9, 0), Extent.OfTheGround(record, 0, 10, 0), Extent.OfTheGround(record, 0, 6, 0))).IsEqualTo((true, false, false));
    }

    [Test]
    public async Task A_goal_floor_is_the_level_ground_of_one_owner()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 0, 9, Shape);
        record.LayRect(5, 0, 6, 4, 0, 9, RecordFixtures.Ground);
        record.LayRect(0, 5, 4, 5, 0, 8, Shape);

        await Assert.That(RoomFloor.Under(record, (2, 2))).IsEqualTo(new ColumnRect(0, 0, 5, 5));
    }

    [Test]
    public async Task A_way_ends_at_the_seat_or_at_each_place_that_reaches_a_block()
    {
        var places = Enumerable.Range(0, 9).Select(x => new WalkPlace(x, 0, 1)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 9, 1));
        var space = new Space(new WorldProvenance(), new VoxelWorld(), ground);
        var spawn = new Seated("s", PieceKinds.Spawn, PieceKinds.Spawn, "red", PlayRole.Start, 0, new WalkPlace(0, 0, 1));
        var goal = spawn with { Reached = [(8, 1, 0)] };

        await Assert.That(spawn.Ends(space)).IsEquivalentTo([new WalkPlace(0, 0, 1)]);
        await Assert.That(goal.Ends(space).Min(place => place.X)).IsEqualTo(4);
    }

    [Test]
    public async Task A_way_through_a_seal_counts_the_players_gap_of_its_blocks()
    {
        var places = Enumerable.Range(0, 5).Select(x => new WalkPlace(x, 0, 1)).ToList();
        var stop = WayStop.At("a", places[0]);
        var way = new WayFound(new WalkPath(places, new WalkCost()), stop, stop, 1, 0, 0, null);
        HashSet<BlockPlace> seal = [.. from y in Enumerable.Range(1, 3) from z in Enumerable.Range(0, 2) select new BlockPlace(2, y, z)];

        await Assert.That(way.Broken(seal)).IsEqualTo(2);
    }

    [Test]
    public async Task A_ladder_takes_a_way_up_with_no_block_placed()
    {
        var ground = WalkGround.OfSpans([(0, 0, 0, 0), (1, 0, 0, 6)], [], [(0, 0, WalkLift.Climbed(1, 7))]);
        var (foot, top) = (new WalkPlace(0, 0, 1), new WalkPlace(1, 0, 7));

        var way = WayFound.Between(new Space(new WorldProvenance()), ground, [WayStop.At("a", foot)], [], [WayStop.At("b", top)], 1, 2, WalkAim.Reach);

        await Assert.That((way!.Path.Places[^1], way.MostAtOnce)).IsEqualTo((top, 0));
    }

    [Test]
    public async Task A_narrow_place_is_named_by_what_stands_in_its_room()
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        var path = new PieceId(PieceKinds.Path, "paving", 0);
        var rock = new PieceId(PieceKinds.Boulder, "rock", 0);
        record.LayRect(1, 0, 1, 0, 0, 0, path);
        record.LayRect(3, 0, 3, 0, 1, 2, rock);
        world.SetBlock(1, 0, 0, Blocks.Stone);
        world.SetBlock(3, 1, 0, Blocks.Stone);

        await Assert.That(WayNarrow.Beside(new Space(record, world), new WalkPlace(1, 0, 1), 3, 3)).IsEqualTo(rock);
    }

    [Test]
    public async Task Glass_stops_the_hand_though_an_eye_passes_it()
    {
        var places = Enumerable.Range(0, 7).Select(x => new WalkPlace(x, 0, 1)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 9, 1));
        var world = new VoxelWorld();
        foreach (var course in Enumerable.Range(0, 5)) world.SetBlock(7, course, 0, Blocks.GlassPane, 0);
        var goal = new Seated("g", PieceKinds.Destroyable, PlayRegions.Goal, "red", PlayRole.Goal, 0, new WalkPlace(8, 0, 1)) { Reached = [(8, 1, 0)] };

        await Assert.That(goal.Ends(new Space(new WorldProvenance(), world, ground))).IsEmpty();
    }

    // Ground of courses 0..3 at x 0, 0..9 at x 1, a chest on the floor of the world at x 2 and nothing past it, killed at course 5.
    private static Space Killed()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 3, Shape);
        record.Lay(1, 0, 0, 9, Shape);
        record.Lay(2, 0, 5, 5, Chest);
        var world = new VoxelWorld();
        world.SetBlock(2, 5, 0, Blocks.Chest);
        return new Space(record, world, Standing: Standing.Stated(new MapIntent { KillHeight = 5 }));
    }

    [Test]
    public async Task Void_and_the_rim_beside_it_are_asked_from_the_kill_height_up()
    {
        var space = Killed();

        await Assert.That(Enumerable.Range(0, 4).Select(x => Extent.Void(space, (x, 0)))).IsEquivalentTo([true, false, false, true]);
        await Assert.That(Enumerable.Range(0, 4).Select(x => Extent.Rim(space, (x, 0)))).IsEquivalentTo([false, true, true, false]);
    }

    [Test]
    public async Task A_goal_counts_ground_topping_at_the_floor_as_land_and_a_piece_there_as_none()
    {
        var space = Killed();
        space.Record.Lay(4, 0, 20, 22, new PieceId(PieceKinds.Destroyable, "red", 0));
        space.Record.Lay(8, 0, 0, 5, Shape);

        var goal = VoidGoals.Of(space, new PieceId(PieceKinds.Destroyable, "red", 0))!;

        await Assert.That((goal.Nearest, goal.OverLand)).IsEqualTo((2, 0));
        await Assert.That(goal.Sides).IsEquivalentTo([new LandAhead(Side.West, 2, (1, 0), 9), new LandAhead(Side.East, 3, (8, 0), 5)]);
    }

    [Test]
    public async Task Fluid_running_out_over_a_column_that_is_void_at_the_kill_height_is_held()
    {
        var space = Killed();
        foreach (var (x, y, z) in new[] { (-1, 3, 0), (0, 3, 1), (0, 3, -1), (0, 2, 0) }) space.World!.SetBlock(x, y, z, Blocks.Stone);
        space.World!.SetBlock(0, 3, 0, Blocks.StationaryWater);
        space.Record.Lay(1, 0, 0, 2, Shape);

        await Assert.That(Relations.FluidHeld(space, Subject.Map)!.Holds).IsFalse();
        await Assert.That(Relations.FluidHeld(space with { Standing = Standing.Stated(new MapIntent { KillHeight = 12 }) }, Subject.Map)!.Holds).IsTrue();
    }

    [Test]
    public async Task The_land_of_a_board_is_every_island_and_its_stated_zone_is_read_before_anything_is_built()
    {
        var board = new[] { new ColumnRect(0, 0, 4, 4), new ColumnRect(8, 0, 12, 4) }
            .Select((rect, index) => new BoardRegion(BoardRegions.Island, index + 1, null, Columns.Of(rect), [])).ToList();
        var intent = new MapIntent { Build = new BuildIntent { Areas = [new Rectangle(4, 0, 8, 4), new Rectangle(20, 0, 22, 2)] } };
        var space = new Space(new WorldProvenance(), Board: board, Standing: Standing.Stated(intent));

        await Assert.That(RegionCount.Land(space)!.Count).IsEqualTo(32);
        await Assert.That(RegionCount.Land(new Space(new WorldProvenance()))).IsNull();
        await Assert.That(BuildZones.Stated(space).Select(piece => piece.Count)).IsEquivalentTo([16, 4]);
        await Assert.That(BuildZones.Pieces(space)).IsEmpty();
    }

    // Ground at x 0..3 and 7..9, and a bridge granted between them.
    private static WalkGround Bridged() => new(
        Enumerable.Range(0, 10).Where(x => x is < 4 or > 6).Select(x => new WalkPlace(x, 0, 9)).ToHashSet(),
        Enumerable.Range(4, 3).Select(x => new WalkPlace(x, 0, 9)).ToHashSet(), ColumnRect.FromSize(0, 0, 10, 1));

    [Test]
    public async Task A_walk_over_a_bridge_is_a_walked_a_built_and_a_walked_stretch()
    {
        var path = Walks.Between(new(0, 0, 9), new(9, 0, 9), Bridged(), MeasureWay.FewestBlocksWalk)!;

        var stretches = Walks.Segments(path, Bridged());

        await Assert.That(stretches.Select(stretch => (stretch.Built, stretch.Distance, stretch.Blocks))).IsEquivalentTo([(false, 3, 0), (true, 3, 3), (false, 3, 0)]);
        await Assert.That(stretches.Select(stretch => (stretch.Places[0].X, stretch.Places[^1].X))).IsEquivalentTo([(0, 3), (3, 6), (6, 9)]);
        await Assert.That(Walks.Between(new(0, 0, 9), new(9, 0, 9), Bridged(), MeasureWay.WalkOnFoot)).IsNull();
        await Assert.That(Walks.Between(new(0, 0, 9), new(3, 0, 9), Bridged(), MeasureWay.WalkOnFoot)!.Cost.Distance).IsEqualTo(3);

        var onFoot = Walks.Field(new(0, 0, 9), Bridged(), MeasureWay.WalkOnFoot);
        await Assert.That(onFoot.Values.All(cost => cost.Blocks == 0)).IsTrue();
        await Assert.That(onFoot.ContainsKey(new(9, 0, 9))).IsFalse();
        await Assert.That(Walks.Field(new(0, 0, 9), Bridged(), MeasureWay.FewestBlocksWalk).ContainsKey(new(9, 0, 9))).IsTrue();
    }

    [Test]
    public async Task The_shortest_walk_climbs_with_blocks_where_the_one_with_the_fewest_goes_round()
    {
        // A wall three blocks high between two places, open at z 5.
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x < 5; x++)
            for (var z = 0; z < 6; z++) places.Add(new(x, z, x == 2 && z < 5 ? 12 : 9));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 5, 6));

        var shortest = Walks.Between(new(0, 0, 9), new(4, 0, 9), ground, MeasureWay.ShortestWalk)!;
        var fewest = Walks.Between(new(0, 0, 9), new(4, 0, 9), ground, MeasureWay.FewestBlocksWalk)!;

        await Assert.That((shortest.Cost.Distance, shortest.Cost.Blocks)).IsEqualTo((4, 2));
        await Assert.That(fewest.Cost.Blocks).IsEqualTo(0);
        await Assert.That(fewest.Cost.Distance).IsGreaterThan(4);
        await Assert.That(Walks.Segments(shortest, ground).Sum(stretch => stretch.Blocks)).IsEqualTo(shortest.Cost.Blocks);
    }

    [Test]
    [Arguments(2, true)]
    [Arguments(8, false)]
    public async Task A_piece_is_reached_on_foot_where_a_spawn_walks_to_it_and_not_where_it_bridges(int x, bool onFoot)
    {
        var record = new WorldProvenance();
        record.Lay(x, 0, 9, 9, Chest);
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(9) }] };

        await Assert.That(Relations.ReachableOnFoot(new Space(record, Ground: Bridged(), Standing: Standing.Stated(intent)), Chest).Holds).IsEqualTo(onFoot);
    }
}
