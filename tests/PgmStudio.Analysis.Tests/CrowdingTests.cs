using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>The space round a location and round a goal, and what stands in it.</summary>
public sealed class CrowdingTests
{
    private const int Floor = 64;

    [Test]
    public async Task The_space_round_a_location_holds_what_stands_beside_the_player_and_never_the_ground_under_it()
    {
        // ground at y 63, a wall one block high along x = 3
        bool Stands(int x, int y, int z) => y < Floor || (x == 3 && y == Floor);
        var crowd = Crowding.In(Crowding.Round(new WalkPlace(0, 0, Floor)), Stands);
        await Assert.That(crowd.Space).IsEqualTo(9 * 9 * 3);
        await Assert.That(crowd.Blocks.Count).IsEqualTo(9);
        await Assert.That(crowd.Blocks.All(block => block.X == 3 && block.Y == Floor)).IsTrue();
    }

    [Test]
    public async Task The_space_round_a_goal_leaves_its_own_blocks_out_and_reaches_its_top()
    {
        var box = new BlockBox(0, Floor + 2, 0, 0, Floor + 3, 0);
        bool Stands(int x, int y, int z) => (x == 0 && z == 0 && y >= Floor + 2) || (x == 4 && z == 0);
        var crowd = Crowding.In(Crowding.Round(box, new WalkPlace(1, 0, Floor)), Stands, box);
        await Assert.That(crowd.Space).IsEqualTo(9 * 9 * 4 - 2);
        await Assert.That(crowd.Blocks.Count).IsEqualTo(4);
    }

    [Test]
    public async Task A_way_through_a_corridor_is_more_crowded_than_one_across_open_ground()
    {
        var cells = from x in Enumerable.Range(0, 41) from z in Enumerable.Range(-6, 13) select (x, z);
        var places = cells.Select(cell => new WalkPlace(cell.x, cell.z, Floor)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(),
            Cells.BoundingBox(places.Select(p => p.Cell).ToHashSet()));
        var goal = new GoalTarget("monument", "east", "blue", new BlockBox(40, Floor + 2, 0, 40, Floor + 3, 0));
        var red = new NavPoint("spawn", "red", "red", 0, 0, Floor);
        bool Corridor(int x, int y, int z) => Math.Abs(z) == 2 && x is > 5 and < 35 && y >= Floor;
        bool Open(int x, int y, int z) => false;

        var read = GoalSight.Read(goal, ground, Open, [red]);
        var walled = Crowding.OfWays(read, Corridor, ground).Single();
        var open = Crowding.OfWays(read, Open, ground).Single();
        await Assert.That(open.Mean).IsEqualTo(0.0);
        await Assert.That(walled.Mean).IsGreaterThan(0.05);
        await Assert.That(walled.Most.X).IsGreaterThan(5).And.IsLessThan(35);
        await Assert.That(walled.Steps.Count).IsEqualTo(read.Journeys.Single().Steps.Count);
    }

    private static WalkGround GroundOf(IEnumerable<WalkPlace> places)
    {
        var set = places.ToHashSet();
        return new WalkGround(set, new HashSet<WalkPlace>(), Cells.BoundingBox(set.Select(p => p.Cell).ToHashSet()));
    }

    /// <summary>A plain at y64 with a pillar 5 by 5 rising 12 blocks out of it and a goal on its top: the ground
    /// round the box lies under the seat wherever the pillar's top does not reach.</summary>
    [Test]
    public async Task A_goal_on_a_pillar_stands_high_over_the_ground_round_it()
    {
        const int top = Floor + 12;
        var places = from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41)
            select new WalkPlace(x, z, Math.Abs(x) <= 2 && Math.Abs(z) <= 2 ? top : Floor);
        var ground = GroundOf(places);
        var goal = new GoalTarget("monument", "pillar", "blue", new BlockBox(0, top + 2, 0, 0, top + 3, 0));
        var red = new NavPoint("spawn", "red", "red", -20, 0, Floor);
        var raised = Crowding.RiseOf(GoalSight.Read(goal, ground, (_, _, _) => false, [red]), ground)!;
        await Assert.That(raised.Columns).IsEqualTo(9 * 9 - 1);
        await Assert.That(raised.Rise).IsEqualTo(12);
        await Assert.That(raised.Falls).IsEqualTo(56.0 / 80);
        await Assert.That(raised.Void).IsEqualTo(0.0);
        await Assert.That(raised.Platform).IsEqualTo(24).Because("the pillar's top is 5 by 5, the box's column left out");

        var flat = GroundOf(from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41)
            select new WalkPlace(x, z, Floor));
        var onGround = new GoalTarget("monument", "plain", "blue", new BlockBox(0, Floor + 2, 0, 0, Floor + 3, 0));
        var level = Crowding.RiseOf(GoalSight.Read(onGround, flat, (_, _, _) => false, [red]), flat)!;
        await Assert.That(level.Rise).IsEqualTo(0);
        await Assert.That(level.Falls).IsEqualTo(0.0);
    }

    /// <summary>A way along a ridge one block wide, with the ground two blocks under it on either side, is one
    /// block across; the same way over a plain is as wide as the space round a location, and a hillside rising a
    /// block a column beside it still counts.</summary>
    [Test]
    public async Task A_ridge_one_block_wide_is_the_narrowest_stretch_of_its_way()
    {
        var way = Enumerable.Range(0, 20).Select(x => new WalkPlace(x, 0, Floor)).ToList();
        var ridge = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, z == 0 ? Floor : Floor - 2));
        var plain = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, Floor));
        var hillside = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, Floor + z));

        var narrow = Crowding.Narrowest(way, [.. way.Select((_, i) => Crowding.Across(way, i, ridge))]);
        await Assert.That(narrow.Width).IsEqualTo(1);
        await Assert.That(Crowding.Across(way, 10, plain)).IsEqualTo(2 * Crowding.Radius + 1);
        await Assert.That(Crowding.Across(way, 10, hillside)).IsEqualTo(2 * Crowding.Radius + 1);
    }

    /// <summary>One doorway a block wide on a way across a plain does not make the way narrow: the narrowest
    /// stretch is the widest point of the narrowest run of eight locations.</summary>
    [Test]
    public async Task One_narrow_doorway_does_not_make_a_way_narrow()
    {
        var way = Enumerable.Range(0, 20).Select(x => new WalkPlace(x, 0, Floor)).ToList();
        var widths = way.Select(place => place.X == 10 ? 1 : 9).ToList();
        await Assert.That(Crowding.Narrowest(way, widths).Width).IsEqualTo(9);
    }
}
