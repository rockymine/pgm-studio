using PgmStudio.Geom;

using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>
/// The one traversal every distance is measured with: eight-connected octile distance, a climb priced in the
/// blocks a player places, void bridged at one block a cell, a fall counted and not priced, water slowed,
/// and two aims that can disagree about which route is best.
/// </summary>
public sealed class WalkTests
{
    private static HashSet<Column> Rect(int x0, int z0, int width, int height)
    {
        var cells = new HashSet<Column>();
        for (var x = x0; x < x0 + width; x++)
            for (var z = z0; z < z0 + height; z++)
                cells.Add((x, z));
        return cells;
    }

    /// <summary>Ground stated the way a board is drawn — cells and a height apiece — seated into the places
    /// a walk runs over. Every cell holds one, which is what a board with nothing stacked on it is.</summary>
    private static WalkGround Board(IReadOnlySet<Column> ground, IReadOnlySet<Column> bridge,
        IReadOnlyDictionary<Column, int> surface, ColumnRect bounds, int blocksPerCell = 1,
        IReadOnlySet<Column>? water = null)
        => new(Seat(ground, surface), Seat(bridge, surface), bounds, blocksPerCell, water);

    private static HashSet<WalkPlace> Seat(IEnumerable<Column> cells,
        IReadOnlyDictionary<Column, int> surface)
        => [.. cells.Select(cell => new WalkPlace(cell.X, cell.Z, surface.GetValueOrDefault(cell)))];

    /// <summary>The one place a cell holds on a board drawn this way.</summary>
    private static WalkPlace At(WalkGround ground, Column cell) => ground.Stand(cell)!.Value;

    /// <summary>Flat ground of one height, nothing to bridge, no water.</summary>
    private static WalkGround Flat(int width, int height, int surface = 10)
    {
        var ground = Rect(0, 0, width, height);
        return Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => surface), ColumnRect.FromSize(0, 0, width, height));
    }

    [Test]
    public async Task A_straight_run_is_its_own_length_in_blocks()
    {
        var walkable = Flat(20, 5);
        var path = Walk.Between(At(walkable, (0, 0)), At(walkable, (10, 0)), walkable);
        await Assert.That(path).IsNotNull();
        await Assert.That(path!.Cost.Distance).IsEqualTo(10);
        await Assert.That(path.Cost.Blocks).IsEqualTo(0);
    }

    [Test]
    public async Task A_diagonal_run_costs_the_root_two_a_player_walks_not_the_staircase()
    {
        // Ten cells across and ten down: an axis-aligned walk reports 20, a player walks 14.1.
        var walkable = Flat(20, 20);
        var path = Walk.Between(At(walkable, (0, 0)), At(walkable, (10, 10)), walkable);
        await Assert.That(path!.Cost.Distance).IsEqualTo(14);
    }

    /// <summary>Two cells touching only at their corner are not joined: the diagonal between them crosses
    /// nothing on either side, so there is no route at all.</summary>
    [Test]
    public async Task A_diagonal_may_not_cut_a_corner_across_void()
    {
        var ground = new HashSet<Column> { (0, 0), (1, 1) };
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 4, 4));
        await Assert.That(Walk.Between(At(walkable, (0, 0)), At(walkable, (1, 1)), walkable)).IsNull();
    }

    /// <summary><b>And a single void side refuses it too.</b> Ground on one side of the squeeze and a drop on
    /// the other is a corner a player goes round rather than across, so the two ends stay joined — by the L
    /// through the solid side, at what that L costs rather than at the diagonal's 1.41.</summary>
    [Test]
    public async Task A_diagonal_may_not_cut_a_corner_past_one_void()
    {
        //  (0,1) ground   (1,1) ground     the diagonal (0,0) → (1,1) squeezes between (1,0), which is
        //  (0,0) ground   (1,0) VOID       void, and (0,1), which is not.
        var ground = new HashSet<Column> { (0, 0), (0, 1), (1, 1) };
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 4, 4));
        var path = Walk.Between(At(walkable, (0, 0)), At(walkable, (1, 1)), walkable);

        await Assert.That(path).IsNotNull();
        await Assert.That(path!.Cost.Distance).IsEqualTo(2);
        await Assert.That(path.Cells.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_rise_of_one_is_walked_and_costs_nothing()
    {
        var ground = Rect(0, 0, 6, 1);
        var surface = ground.ToDictionary(cell => cell, cell => 10 + cell.X);   // one block a step
        var walkable = Board(ground, new HashSet<Column>(), surface, ColumnRect.FromSize(0, 0, 6, 1));
        await Assert.That(Walk.Between(At(walkable, (0, 0)), At(walkable, (5, 0)), walkable)!.Cost.Blocks).IsEqualTo(0);
    }

    [Test]
    public async Task A_rise_costs_one_block_less_than_its_height()
    {
        // A single step up of four: three blocks placed. Two would cost one, three would cost two.
        var ground = Rect(0, 0, 2, 1);
        var surface = new Dictionary<Column, int> { [(0, 0)] = 10, [(1, 0)] = 14 };
        var walkable = Board(ground, new HashSet<Column>(), surface, ColumnRect.FromSize(0, 0, 2, 1));
        await Assert.That(Walk.Between(At(walkable, (0, 0)), At(walkable, (1, 0)), walkable)!.Cost.Blocks).IsEqualTo(3);
    }

    [Test]
    public async Task A_fall_costs_no_block_and_a_deep_one_is_counted()
    {
        var ground = Rect(0, 0, 3, 1);
        // 20 → 17 is free; 17 → 10 is a seven-block fall.
        var surface = new Dictionary<Column, int> { [(0, 0)] = 20, [(1, 0)] = 17, [(2, 0)] = 10 };
        var walkable = Board(ground, new HashSet<Column>(), surface, ColumnRect.FromSize(0, 0, 3, 1));

        var cost = Walk.Between(At(walkable, (0, 0)), At(walkable, (2, 0)), walkable)!.Cost;
        await Assert.That(cost.Blocks).IsEqualTo(0);
        await Assert.That(cost.Falls).IsEqualTo(1);
        await Assert.That(cost.GreatestFall).IsEqualTo(7);
    }

    [Test]
    public async Task A_fall_that_hurts_gives_way_to_a_stair_that_costs_less_walking_than_its_weight()
    {
        // A ledge at 20 over a floor at 7, and a stair beside it falling 3 a cell to the floor's far end.
        var ground = Rect(0, 0, 6, 2);
        int[] stair = [20, 17, 14, 11, 8, 7];
        var surface = ground.ToDictionary(cell => cell, cell => cell.Z == 0 ? stair[cell.X] : cell.X == 0 ? 20 : 7);
        var walkable = Board(ground, new HashSet<Column>(), surface, ColumnRect.FromSize(0, 0, 6, 2));

        var path = Walk.Between(At(walkable, (0, 1)), At(walkable, (1, 1)), walkable)!;

        await Assert.That(path.Cost.GreatestFall).IsLessThanOrEqualTo(Step.MaxSafeFall + 1)
            .Because("the 13-block fall beside the start is charged 20 blocks of walking, and the stair is 5 or 6");
        await Assert.That(path.Cost.Distance).IsLessThan(10);
    }

    [Test]
    public async Task Bridged_void_costs_one_block_a_cell()
    {
        var ground = new HashSet<Column> { (0, 0), (4, 0) };
        var bridge = new HashSet<Column> { (1, 0), (2, 0), (3, 0) };
        var surface = Rect(0, 0, 5, 1).ToDictionary(cell => cell, _ => 10);
        var walkable = Board(ground, bridge, surface, ColumnRect.FromSize(0, 0, 5, 1));

        var cost = Walk.Between(At(walkable, (0, 0)), At(walkable, (4, 0)), walkable)!.Cost;
        await Assert.That(cost.Blocks).IsEqualTo(3);
        await Assert.That(cost.Distance).IsEqualTo(4);
    }

    [Test]
    public async Task Water_costs_no_block_and_doubles_the_distance_it_covers()
    {
        var ground = Rect(0, 0, 5, 1);
        var surface = ground.ToDictionary(cell => cell, _ => 10);
        var water = new HashSet<Column> { (1, 0), (2, 0), (3, 0) };
        var walkable = Board(ground, new HashSet<Column>(), surface,
            ColumnRect.FromSize(0, 0, 5, 1), 1, water);

        var cost = Walk.Between(At(walkable, (0, 0)), At(walkable, (4, 0)), walkable)!.Cost;
        await Assert.That(cost.Blocks).IsEqualTo(0);
        await Assert.That(cost.Distance).IsEqualTo(7);       // one dry step, three swum, one dry
    }

    [Test]
    public async Task Travel_takes_the_short_way_and_reach_takes_the_cheap_one()
    {
        // A short bridge over four cells of void, or a long way round on solid ground.
        var ground = new HashSet<Column> { (0, 0), (5, 0) };
        for (var x = 0; x <= 5; x++) { ground.Add((x, 6)); }
        for (var z = 0; z <= 6; z++) { ground.Add((0, z)); ground.Add((5, z)); }
        var bridge = new HashSet<Column> { (1, 0), (2, 0), (3, 0), (4, 0) };
        var surface = Rect(0, 0, 6, 7).ToDictionary(cell => cell, _ => 10);
        var walkable = Board(ground, bridge, surface, ColumnRect.FromSize(0, 0, 6, 7));

        var travel = Walk.Between(At(walkable, (0, 0)), At(walkable, (5, 0)), walkable, WalkAim.Travel)!.Cost;
        var reach = Walk.Between(At(walkable, (0, 0)), At(walkable, (5, 0)), walkable, WalkAim.Reach)!.Cost;

        await Assert.That(travel.Blocks).IsEqualTo(4);       // straight over the void
        await Assert.That(reach.Blocks).IsEqualTo(0);        // all the way round
        await Assert.That(reach.Distance).IsGreaterThan(travel.Distance);
    }

    [Test]
    public async Task A_plan_answers_in_blocks_and_not_in_cells()
    {
        // Ten cells of five blocks each is fifty blocks, whatever the grid is drawn in.
        var ground = Rect(0, 0, 11, 1);
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 11, 1), 5);
        await Assert.That(Walk.Between(At(walkable, (0, 0)), At(walkable, (10, 0)), walkable)!.Cost.Distance).IsEqualTo(50);
    }

    [Test]
    public async Task An_unreachable_target_answers_nothing_rather_than_a_number()
    {
        var ground = new HashSet<Column> { (0, 0), (9, 9) };
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 10, 10));
        await Assert.That(Walk.Between(At(walkable, (0, 0)), At(walkable, (9, 9)), walkable)).IsNull();
    }

    [Test]
    public async Task Where_two_routes_tie_the_one_further_from_the_void_wins()
    {
        // A twenty-wide slab: every crossing from west to east is the same length, and the middle rows are
        // the ones with room either side.
        var walkable = Flat(21, 21);
        var path = Walk.Between(At(walkable, (0, 10)), At(walkable, (20, 10)), walkable)!;
        var strayed = path.Cells.Min(cell => Math.Min(cell.Z, 20 - cell.Z));
        await Assert.That(strayed).IsGreaterThanOrEqualTo(10);
    }

    [Test]
    public async Task A_field_prices_every_cell_the_way_one_journey_would()
    {
        var ground = new HashSet<Column> { (0, 0), (4, 0) };
        var bridge = new HashSet<Column> { (1, 0), (2, 0), (3, 0) };
        var surface = Rect(0, 0, 5, 1).ToDictionary(cell => cell, _ => 10);
        var walkable = Board(ground, bridge, surface, ColumnRect.FromSize(0, 0, 5, 1));

        var field = Walk.Field(At(walkable, (0, 0)), walkable, WalkAim.Reach);
        await Assert.That(field[At(walkable, (4, 0))].Blocks).IsEqualTo(3);
        await Assert.That(field[At(walkable, (4, 0))]).IsEqualTo(Walk.Between(At(walkable, (0, 0)), At(walkable, (4, 0)), walkable, WalkAim.Reach)!.Cost);
    }

    [Test]
    public async Task Comfort_pays_for_the_wider_crossing_that_travel_will_not()
    {
        // Two rooms joined two ways: a three-wide passage straight between them, and a nine-wide one a
        // little further down. Travel takes the near one; comfort pays for the room either side.
        var ground = new HashSet<Column>();
        foreach (var cell in Rect(0, 0, 8, 31)) ground.Add(cell);
        foreach (var cell in Rect(20, 0, 8, 31)) ground.Add(cell);
        foreach (var cell in Rect(8, 14, 12, 3)) ground.Add(cell);
        foreach (var cell in Rect(8, 18, 12, 9)) ground.Add(cell);

        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.Around(ground));
        var clearance = Columns.Of(ground.Select(column => (Column)column)).StepsIn();

        var travel = Walk.Between(At(walkable, (4, 15)), At(walkable, (23, 15)), walkable)!;
        var comfort = Walk.Between(At(walkable, (4, 15)), At(walkable, (23, 15)), walkable, WalkAim.Comfort)!;

        await Assert.That(comfort.Cells.Min(cell => clearance[cell]))
            .IsGreaterThan(travel.Cells.Min(cell => clearance[cell]));
        await Assert.That(comfort.Cost.Distance).IsGreaterThan(travel.Cost.Distance);
        await Assert.That(comfort.Cost.Distance - travel.Cost.Distance).IsLessThanOrEqualTo(Walk.Detour);
    }

    [Test]
    public async Task Comfort_never_strays_further_than_the_allowance()
    {
        // One room with a pillar in it: comfort goes round the far side of the pillar only while that stays
        // inside the allowance, which is what stops a standoff route wandering.
        var ground = new HashSet<Column>(Rect(0, 0, 41, 41));
        foreach (var cell in Rect(18, 15, 5, 11)) ground.Remove(cell);
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 41, 41));

        var travel = Walk.Between(At(walkable, (0, 20)), At(walkable, (40, 20)), walkable)!;
        var comfort = Walk.Between(At(walkable, (0, 20)), At(walkable, (40, 20)), walkable, WalkAim.Comfort)!;
        await Assert.That(comfort.Cost.Distance - travel.Cost.Distance).IsLessThanOrEqualTo(Walk.Detour);
    }

    /// <summary>A ring: two arms of equal length round a hole three cells wide.</summary>
    private static WalkGround Ring()
    {
        var ground = new HashSet<Column>(Rect(0, 0, 9, 7));
        foreach (var cell in Rect(3, 2, 3, 3)) ground.Remove(cell);
        return Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 9, 7));
    }

    [Test]
    public async Task A_field_reaches_only_what_the_origin_connects_to()
    {
        var ground = new HashSet<Column>(Rect(0, 0, 3, 2));
        foreach (var cell in Rect(4, 0, 3, 2)) ground.Add(cell);
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 7, 2));

        var field = Walk.Field(At(walkable, (0, 0)), walkable);
        await Assert.That(field.ContainsKey(At(walkable, (2, 1)))).IsTrue();
        await Assert.That(field.ContainsKey(At(walkable, (4, 0)))).IsFalse().Because("the far block is a separate component");
    }

    /// <summary>A field prices every place by extending its predecessor's tally one step, and a single walk
    /// prices its whole route in one pass — so the two must agree on every place, over ground that climbs,
    /// drops, bridges and wades.</summary>
    [Test]
    [Arguments(WalkAim.Travel)]
    [Arguments(WalkAim.Reach)]
    public async Task A_field_prices_every_place_as_the_walk_to_it_does(WalkAim aim)
    {
        var ground = new HashSet<Column>(Rect(0, 0, 14, 11));
        foreach (var cell in Rect(6, 2, 2, 7)) ground.Remove(cell);
        var bridge = new HashSet<Column>(Rect(6, 2, 2, 7));
        var surface = Rect(0, 0, 14, 11).ToDictionary(cell => cell, cell => 10 + (cell.X * 7 + cell.Z * 3) % 6 * 2);
        var walkable = Board(ground, bridge, surface, ColumnRect.FromSize(0, 0, 14, 11),
            water: new HashSet<Column>(Rect(10, 0, 2, 11)));
        var from = At(walkable, (0, 0));

        var field = Walk.Field(from, walkable, aim);
        var disagree = field.Where(entry => Walk.Between(from, entry.Key, walkable, aim)!.Cost != entry.Value)
                            .Select(entry => entry.Key).ToList();

        await Assert.That(field.Count).IsGreaterThan(100);
        await Assert.That(field.Values.Any(cost => cost.Blocks > 0)).IsTrue();
        await Assert.That(field.Values.Any(cost => cost.Falls > 0)).IsTrue();
        await Assert.That(disagree).IsEmpty();
    }

    [Test]
    public async Task A_walk_routes_round_a_wall_rather_than_through_it()
    {
        // A U of ground with a wall down the middle: the two arm tops are two cells apart in a straight line
        // and a long way apart on foot, which is the difference a straight-line measure cannot see.
        var ground = new HashSet<Column>(Rect(0, 0, 5, 5));
        for (var z = 1; z <= 4; z++) ground.Remove((2, z));
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 5, 5));

        var walked = Walk.Between(At(walkable, (1, 4)), At(walkable, (3, 4)), walkable)!;
        await Assert.That(walked.Cost.Distance).IsGreaterThan(2);
        await Assert.That(walked.Cells.Any(cell => cell.Z == 0)).IsTrue().Because("the base is the only way round");
    }

    [Test]
    public async Task A_corridor_carries_both_arms_where_one_route_commits_to_one()
    {
        var ring = Ring();
        var north = ring.Ground.Where(place => place.Z <= 1).ToHashSet();
        var south = ring.Ground.Where(place => place.Z >= 5).ToHashSet();

        var ribbon = Walk.Corridor(At(ring, (0, 3)), At(ring, (8, 3)), ring, 0.30);
        await Assert.That(ribbon.Overlaps(north)).IsTrue();
        await Assert.That(ribbon.Overlaps(south)).IsTrue();

        // A single route can only ever carry one side, so the other reads unused however many players walk it.
        var route = Walk.Between(At(ring, (0, 3)), At(ring, (8, 3)), ring)!.Places.ToHashSet();
        var arms = (route.Overlaps(north) ? 1 : 0) + (route.Overlaps(south) ? 1 : 0);
        await Assert.That(arms).IsEqualTo(1);
    }

    [Test]
    public async Task A_corridor_stops_at_the_slack_budget()
    {
        // The north way round is the short one; the south bay is a long way further.
        var ground = new HashSet<Column>(Rect(0, 0, 9, 8));
        foreach (var cell in Rect(3, 2, 3, 2)) ground.Remove(cell);
        foreach (var cell in Rect(1, 4, 7, 3)) ground.Remove(cell);
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 9, 8));

        var bay = At(walkable, (4, 7));
        await Assert.That(Walk.Corridor(At(walkable, (0, 3)), At(walkable, (8, 3)), walkable, 0.30).Contains(bay)).IsFalse();
        await Assert.That(Walk.Corridor(At(walkable, (0, 3)), At(walkable, (8, 3)), walkable, 3.0).Contains(bay)).IsTrue();
    }

    [Test]
    public async Task A_corridor_is_empty_when_the_ends_do_not_connect()
    {
        var ground = new HashSet<Column>(Rect(0, 0, 3, 2));
        foreach (var cell in Rect(4, 0, 3, 2)) ground.Add(cell);
        var walkable = Board(ground, new HashSet<Column>(),
            ground.ToDictionary(cell => cell, _ => 10), ColumnRect.FromSize(0, 0, 7, 2));
        await Assert.That(Walk.Corridor(At(walkable, (0, 0)), At(walkable, (6, 0)), walkable, 0.30)).IsEmpty();
    }

    /// <summary>A yard under a deck: one cell, two places, and no way between them. The pair the walk could
    /// not tell apart while its node was a cell.</summary>
    private static WalkGround Stacked()
    {
        var places = new HashSet<WalkPlace>();
        var clear = new Dictionary<WalkPlace, int>();
        for (var x = 0; x < 9; x++)
            for (var z = 0; z < 5; z++)
            {
                var yard = new WalkPlace(x, z, 7);
                places.Add(yard);
                places.Add(new WalkPlace(x, z, 27));
                clear[yard] = 13;                             // roofed at 20, thirteen blocks over the yard
            }
        return new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 9, 5), 1, null, clear);
    }

    [Test]
    public async Task A_stacked_cell_holds_a_place_for_each_storey()
    {
        var board = Stacked();
        await Assert.That(board.Footprint.Count).IsEqualTo(45);
        await Assert.That(board.Passable.Count).IsEqualTo(90);
        await Assert.That(board.Stacks[(4, 2)].Select(place => place.Y)).IsEquivalentTo(new[] { 7, 27 });
    }

    [Test]
    public async Task A_cell_naming_no_storey_means_the_one_a_player_walks_in_at()
    {
        var board = Stacked();
        await Assert.That(board.Stand((4, 2))).IsEqualTo(new WalkPlace(4, 2, 7));
        await Assert.That(board.Nearest((4, 2), 30)).IsEqualTo(new WalkPlace(4, 2, 27));
        await Assert.That(board.Nearest((4, 2), 9)).IsEqualTo(new WalkPlace(4, 2, 7));
    }

    /// <summary>The whole point: a route along the yard stays on the yard, and one along the deck stays on
    /// the deck. A walk keyed on the cell answered one of the two for both.</summary>
    [Test]
    public async Task A_route_keeps_to_the_storey_it_started_on()
    {
        var board = Stacked();
        var below = Walk.Between(new WalkPlace(0, 2, 7), new WalkPlace(8, 2, 7), board)!;
        var above = Walk.Between(new WalkPlace(0, 2, 27), new WalkPlace(8, 2, 27), board)!;

        await Assert.That(below.Places.All(place => place.Y == 7)).IsTrue();
        await Assert.That(above.Places.All(place => place.Y == 27)).IsTrue();
        await Assert.That(below.Cost.Distance).IsEqualTo(above.Cost.Distance);
        await Assert.That(below.Cost.Blocks).IsEqualTo(0);
    }

    /// <summary>A roof thirteen blocks over the yard is not a step onto a deck twenty over it, so the two
    /// storeys are separate boards however much of one cell they share.</summary>
    [Test]
    public async Task A_roofed_storey_is_not_a_step_from_the_one_over_it()
        => await Assert.That(Walk.Between(new WalkPlace(0, 2, 7), new WalkPlace(8, 2, 27), Stacked())).IsNull();

    /// <summary>Cut the roof away over one cell and the two storeys join there — the clearance is the only
    /// thing keeping them apart, which is what makes a stairwell a stairwell.</summary>
    [Test]
    public async Task A_gap_in_the_roof_joins_the_two_storeys()
    {
        var board = Stacked();
        var open = new Dictionary<WalkPlace, int>(board.Clear!);
        open.Remove(new WalkPlace(4, 2, 7));
        var holed = new WalkGround(board.Ground, board.Bridgeable, board.Bounds, 1, null, open);

        var path = Walk.Between(new WalkPlace(0, 2, 7), new WalkPlace(8, 2, 27), holed);
        await Assert.That(path).IsNotNull();
        await Assert.That(path!.Places.Any(place => place == new WalkPlace(4, 2, 7))).IsTrue();
        await Assert.That(path.Cost.Blocks).IsEqualTo(19);     // a rise of twenty, one of it free
    }

    [Test]
    public async Task A_comfort_field_is_refused_rather_than_answered_as_travel()
    {
        var walkable = Flat(5, 5);
        await Assert.That(() => Walk.Field(At(walkable, (0, 0)), walkable, WalkAim.Comfort))
            .Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Two fields of ground whose top course is 10, cells x 0–2 and x 6–8, with nothing between
    /// them — and, where <paramref name="crown"/> is set, a tree's crown hung level with the fields across the
    /// three void cells, courses 7–10.</summary>
    private static WalkGround Gap(bool crown)
    {
        var ground = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var pieces = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        for (var z = 0; z < 3; z++)
            for (var x = 0; x < 9; x++)
                if (x is < 3 or > 5) ground.Add((x, z, 0, 10));
                else if (crown) pieces.Add((x, z, 7, 10));
        return WalkGround.OfSpans(ground, pieces);
    }

    [Test]
    public async Task A_crown_over_the_void_is_no_place_to_stand()
    {
        // The crown's top is level with both fields, so a walk that stood on it would cross for nothing. A
        // piece's volume is out of the walk: the cells under it hold no place, and the fields do not join.
        var board = Gap(crown: true);
        await Assert.That(board.Stand((4, 1))).IsNull();
        await Assert.That(Walk.Between(At(board, (0, 1)), At(board, (8, 1)), board)).IsNull();
        await Assert.That(board.Footprint.Count).IsEqualTo(Gap(crown: false).Footprint.Count);
    }

    [Test]
    public async Task A_tree_on_ground_leaves_no_place_on_its_crown_and_roofs_what_is_under_it()
    {
        // One cell carries the trunk and the crown over ground (courses 0–10); the one beside it carries
        // only the crown, four courses clear of the ground. The trunk cell is solid to a player and holds no
        // place at all; the crown cell holds the ground under it, roofed at the crown's underside.
        var board = WalkGround.OfSpans(
            [(0, 0, 0, 10), (1, 0, 0, 10)],
            [(0, 0, 11, 18), (1, 0, 15, 18)]);

        await Assert.That(board.Stacks.ContainsKey((0, 0))).IsFalse();
        var under = board.Stacks[(1, 0)];
        await Assert.That(under.Select(place => place.Y)).IsEquivalentTo(new[] { 11 });
        await Assert.That(board.ClearAbove(under[0])).IsEqualTo(4);
        await Assert.That(board.RoofOver(under[0])).IsEqualTo(15);
        await Assert.That(board.UnderSky(under[0])).IsFalse();
    }

    [Test]
    public async Task A_place_with_nothing_stacked_over_it_is_under_open_sky()
    {
        var board = WalkGround.OfSpans([(0, 0, 0, 3)], []);
        var place = board.Stacks[(0, 0)][0];
        await Assert.That(board.RoofOver(place)).IsNull();
        await Assert.That(board.UnderSky(place)).IsTrue();
    }

    /// <summary>A floor at feet height 1 on cell (0, 0), and a ledge at feet height 11 on cell (1, 0): a wall
    /// ten blocks high between them, with <paramref name="lift"/> standing against it on the floor's cell.</summary>
    private static WalkGround Wall(WalkLift? lift)
    {
        var floor = new WalkPlace(0, 0, 1);
        var ledge = new WalkPlace(1, 0, 11);
        var lifts = lift is { } one ? new Dictionary<Column, WalkLift[]> { [(0, 0)] = [one] } : null;
        return new WalkGround(new HashSet<WalkPlace> { floor, ledge }, new HashSet<WalkPlace>(),
            ColumnRect.FromSize(0, 0, 2, 1), 1, null, null, lifts);
    }

    [Test]
    public async Task A_ladder_is_climbed_for_nothing_but_the_climb()
    {
        var bare = Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(1, 0, 11), Wall(null))!;
        var laddered = Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(1, 0, 11), Wall(WalkLift.Climbed(1, 10)))!;

        await Assert.That(bare.Cost.Blocks).IsEqualTo(9).Because("ten blocks up, one of them free");
        await Assert.That(laddered.Cost.Blocks).IsEqualTo(0);
        await Assert.That(laddered.Cost.Distance).IsEqualTo(10).Because("one step across and nine blocks climbed");
    }

    [Test]
    public async Task A_fall_a_ladder_catches_is_no_drop()
    {
        var bare = Walk.Between(new WalkPlace(1, 0, 11), new WalkPlace(0, 0, 1), Wall(null))!;
        var laddered = Walk.Between(new WalkPlace(1, 0, 11), new WalkPlace(0, 0, 1), Wall(WalkLift.Climbed(1, 10)))!;

        await Assert.That((bare.Cost.Falls, bare.Cost.GreatestFall)).IsEqualTo((1, 10));
        await Assert.That((laddered.Cost.Falls, laddered.Cost.GreatestFall)).IsEqualTo((0, 0));
    }

    [Test]
    public async Task A_water_column_is_swum_up_from_the_tunnel_at_its_foot()
    {
        // A tunnel floor at feet height 1 on (0, 0); water from 1 to 10 on (1, 0), stood on at its surface.
        var tunnel = new WalkPlace(0, 0, 1);
        var surface = new WalkPlace(1, 0, 11);
        var lifts = new Dictionary<Column, WalkLift[]> { [(1, 0)] = [WalkLift.Swum(1, 10)] };
        var ground = new WalkGround(new HashSet<WalkPlace> { tunnel, surface }, new HashSet<WalkPlace>(),
            ColumnRect.FromSize(0, 0, 2, 1), 1, null, null, lifts);

        var path = Walk.Between(tunnel, surface, ground)!;

        await Assert.That(path.Cost.Blocks).IsEqualTo(0);
        await Assert.That(path.Cost.Distance).IsEqualTo(10).Because("one step in, a block up, and nine blocks swum");
    }

    [Test]
    public async Task A_ladder_joins_ground_a_free_rise_does_not()
    {
        var bare = Walk.Components(Wall(null), Step.MaxWalk);
        var laddered = Walk.Components(Wall(WalkLift.Climbed(1, 10)), Step.MaxWalk);

        await Assert.That(bare[new WalkPlace(0, 0, 1)]).IsNotEqualTo(bare[new WalkPlace(1, 0, 11)]);
        await Assert.That(laddered[new WalkPlace(0, 0, 1)]).IsEqualTo(laddered[new WalkPlace(1, 0, 11)]);
    }

    /// <summary>Two strips of ground at feet heights <paramref name="near"/> and <paramref name="far"/>, five
    /// cells long each, with <paramref name="gap"/> empty cells between them and nothing to bridge.</summary>
    private static WalkGround Gap(int gap, int near = 1, int far = 1, IReadOnlyDictionary<WalkPlace, int>? clear = null,
        IEnumerable<WalkPlace>? more = null)
    {
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x < 5; x++) places.Add(new WalkPlace(x, 0, near));
        for (var x = 5 + gap; x < 10 + gap; x++) places.Add(new WalkPlace(x, 0, far));
        places.UnionWith(more ?? []);
        return new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 10 + gap, 1), 1, null, clear)
            { Jumps = true };
    }

    [Test]
    public async Task The_sprint_jump_reaches_what_the_game_says()
    {
        await Assert.That(Jump.Reach(0)).IsBetween(4.4, 4.5);
        await Assert.That(Jump.Clears(3, 0)).IsTrue();
        await Assert.That(Jump.Clears(3, 1)).IsFalse().Because("a block up, a jump clears 2.78");
        await Assert.That(Jump.Clears(4, -1)).IsTrue().Because("a block down, a jump clears 4.52");
        await Assert.That(Jump.Reach(2)).IsEqualTo(0.0);
    }

    [Test]
    public async Task A_three_block_gap_is_jumped_for_no_block_and_a_five_block_one_is_not()
    {
        var three = Gap(3);
        var jumped = Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(12, 0, 1), three);
        await Assert.That(jumped).IsNotNull();
        await Assert.That(jumped!.Cost.Blocks).IsEqualTo(0);
        await Assert.That(jumped.Cost.Distance).IsEqualTo(12);

        await Assert.That(Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(14, 0, 1), Gap(5))).IsNull();
    }

    [Test]
    public async Task A_jump_a_block_up_clears_two_blocks_and_not_three()
    {
        await Assert.That(Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(7, 0, 2), Gap(2, far: 2))).IsNotNull();
        await Assert.That(Walk.Between(new WalkPlace(0, 0, 1), new WalkPlace(8, 0, 2), Gap(3, far: 2))).IsNull();
    }

    [Test]
    public async Task A_roof_low_over_the_gap_stops_the_jump()
    {
        // A floor far down in the middle of the gap, roofed at 3: lower than a jump's body over the rim at 1.
        var pit = new WalkPlace(6, 0, -20);
        var roofed = Gap(3, clear: new Dictionary<WalkPlace, int> { [pit] = 23 }, more: [pit]);
        var open = Gap(3, more: [pit]);

        await Assert.That(Walk.Components(roofed, Step.MaxWalk)[new WalkPlace(0, 0, 1)])
            .IsNotEqualTo(Walk.Components(roofed, Step.MaxWalk)[new WalkPlace(12, 0, 1)]);
        await Assert.That(Walk.Components(open, Step.MaxWalk)[new WalkPlace(0, 0, 1)])
            .IsEqualTo(Walk.Components(open, Step.MaxWalk)[new WalkPlace(12, 0, 1)]);
    }

    [Test]
    public async Task A_step_down_into_a_doorway_two_blocks_tall_meets_the_lintel_and_one_three_tall_is_walked()
    {
        var outside = new WalkPlace(0, 0, 11);
        var doorway = new WalkPlace(1, 0, 10);
        var low = new WalkGround(new HashSet<WalkPlace> { outside, doorway }, new HashSet<WalkPlace>(),
            ColumnRect.FromSize(0, 0, 2, 1), Clear: new Dictionary<WalkPlace, int> { [doorway] = 2 });
        var tall = low with { Clear = new Dictionary<WalkPlace, int> { [doorway] = 3 } };

        await Assert.That(low.Steps(outside, doorway)).IsFalse();
        await Assert.That(tall.Steps(outside, doorway)).IsTrue();
    }

    [Test]
    public async Task A_careful_walk_steps_down_a_stair_where_the_shortest_drops_three_blocks()
    {
        var top = new WalkPlace(0, 0, 10);
        var foot = new WalkPlace(1, 0, 7);
        var ground = new WalkGround(new HashSet<WalkPlace> { top, foot, new(0, 1, 9), new(1, 1, 8) },
            new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 2, 2));

        var shortest = Walk.Between(top, foot, ground, WalkAim.Travel)!;
        var careful = Walk.Between(top, foot, ground, WalkAim.Careful)!;

        await Assert.That(shortest.Places.Count).IsEqualTo(2);
        await Assert.That(careful.Places).IsEquivalentTo([top, new WalkPlace(0, 1, 9), new WalkPlace(1, 1, 8), foot]);
    }

    private static WalkGround Hills()
    {
        var ground = Rect(0, 0, 24, 24);
        ground.ExceptWith(Rect(8, 4, 3, 14));
        var bridge = Rect(8, 10, 3, 3);
        return Board(ground, bridge, Rect(0, 0, 24, 24).ToDictionary(cell => cell, cell => 10 + (cell.X * 7 + cell.Z * 5) % 11 / 3), ColumnRect.FromSize(0, 0, 24, 24));
    }

    [Test]
    [Arguments(WalkAim.Travel)]
    [Arguments(WalkAim.Reach)]
    [Arguments(WalkAim.Careful)]
    [Arguments(WalkAim.Comfort)]
    public async Task A_way_asked_twice_is_searched_once(WalkAim aim)
    {
        var ground = Hills();
        var (from, to) = (At(ground, (1, 1)), At(ground, (22, 20)));

        await Assert.That(Walk.Between(from, to, ground, aim)).IsNotNull();
        await Assert.That(ReferenceEquals(Walk.Between(from, to, ground, aim), Walk.Between(from, to, ground, aim))).IsTrue();
        if (aim != WalkAim.Comfort)
            await Assert.That(ReferenceEquals(Walk.Field(from, ground, aim), Walk.Field(from, ground, aim))).IsTrue();
    }

    [Test]
    [Arguments(WalkAim.Travel)]
    [Arguments(WalkAim.Reach)]
    [Arguments(WalkAim.Careful)]
    public async Task What_was_asked_before_changes_no_answer(WalkAim aim)
    {
        var asked = Hills();
        var from = At(asked, (1, 1));
        WalkPlace[] ends = [At(asked, (3, 2)), At(asked, (12, 11)), At(asked, (22, 20)), At(asked, (2, 5))];
        var after = ends.Select(end => Walk.Between(from, end, asked, aim)!).ToList();
        var field = Walk.Field(from, asked, aim);

        foreach (var (end, path) in ends.Zip(after))
        {
            var alone = Walk.Between(from, end, Hills(), aim)!;
            await Assert.That(path.Places.SequenceEqual(alone.Places)).IsTrue();
            await Assert.That(path.Cost).IsEqualTo(alone.Cost);
            await Assert.That(path.Cost).IsEqualTo(Walk.Measure(path.Places, asked));
        }
        await Assert.That(field.SequenceEqual(Walk.Field(from, Hills(), aim))).IsTrue();
    }

    [Test]
    public async Task A_ground_with_places_taken_out_is_searched_afresh()
    {
        var ground = Flat(9, 9);
        var (from, to) = (At(ground, (0, 4)), At(ground, (8, 4)));
        var straight = Walk.Between(from, to, ground)!;
        var round = Walk.Between(from, to, ground.Narrowed(place => place.X != 4 || place.Z > 6), WalkAim.Travel)!;

        await Assert.That(straight.Cost.Distance).IsEqualTo(8);
        await Assert.That(round.Cost.Distance).IsGreaterThan(8);
        await Assert.That(Walk.Between(from, to, ground)!.Cost.Distance).IsEqualTo(8);
    }

    /// <summary>A floor at feet height 10 on x 0 to 3, and ten blocks higher on x 4 to 8 either solid down to
    /// bedrock or a deck with air under it.</summary>
    private static WalkGround Rise(bool solid) => WalkGround.OfSpans(
        [.. Enumerable.Range(0, 9).Select(x => (x, 0, x < 4 || solid ? 0 : 19, x < 4 ? 9 : 19))], []);

    [Test]
    [Arguments(true, null, true)]
    [Arguments(false, null, true)]
    [Arguments(true, 12, true)]
    [Arguments(false, 12, false)]
    [Arguments(false, 19, true)]
    public async Task Over_the_build_ceiling_a_rise_is_climbed_only_where_stairs_can_be_broken_into_it(bool solid, int? ceiling, bool reached)
    {
        var board = Rise(solid) with { Ceiling = ceiling };

        await Assert.That(Walk.Between(At(board, (0, 0)), At(board, (8, 0)), board) is not null).IsEqualTo(reached);
    }

    [Test]
    public async Task A_rise_over_the_ceiling_stays_unreached_where_one_of_its_courses_may_not_be_broken()
    {
        var board = Rise(solid: true) with { Ceiling = 12, Breakable = (_, y, _) => y != 15 };

        await Assert.That(Walk.Between(At(board, (0, 0)), At(board, (8, 0)), board)).IsNull();
    }

    [Test]
    [Arguments(null, true)]
    [Arguments(29, true)]
    [Arguments(19, false)]
    public async Task A_bridge_is_laid_no_higher_than_the_ceiling(int? ceiling, bool reached)
    {
        var shores = Enumerable.Range(0, 15).Where(x => x is < 3 or > 11).Select(x => (x, 0, 29, 29));
        var board = WalkGround.OfBuilt(shores, [], [.. Enumerable.Range(3, 9).Select(x => (Column)(x, 0))], ceiling: ceiling);

        await Assert.That(board.Bridgeable.All(place => ceiling is not { } top || place.Y <= top)).IsTrue();
        await Assert.That(Walk.Between(At(board, (0, 0)), At(board, (14, 0)), board) is not null).IsEqualTo(reached);
    }

    [Test]
    public async Task A_bridge_takes_its_height_from_ground_under_the_ceiling()
    {
        var ground = Enumerable.Range(0, 15).Where(x => x is < 3 or > 11).Select(x => (x, 0, 0, x < 3 ? 9 : 59));
        var board = WalkGround.OfBuilt(ground, [], [.. Enumerable.Range(3, 9).Select(x => (Column)(x, 0))], ceiling: 40);

        await Assert.That(board.Bridgeable.Select(place => place.Y).Distinct()).IsEquivalentTo([10]);
    }
}
