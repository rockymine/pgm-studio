using PgmStudio.Minecraft.Movement;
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
        var box = BlockCuboid.FromLast(0, Floor + 2, 0, 0, Floor + 3, 0);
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
            ColumnRect.Around(places.Select(p => p.Cell).ToHashSet()));
        var goal = new GoalTarget("monument", "east", "blue", BlockCuboid.FromLast(40, Floor + 2, 0, 40, Floor + 3, 0));
        var red = new NavPoint("spawn", "red", "red", 0, 0, Floor);
        bool Corridor(int x, int y, int z) => Math.Abs(z) == 2 && x is > 5 and < 35 && y >= Floor;
        bool Open(int x, int y, int z) => false;

        var walled = GoalSight.Read(goal, ground, Open, Corridor, [red]).Journeys.Single();
        var open = GoalSight.Read(goal, ground, Open, Open, [red]).Journeys.Single();
        await Assert.That(open.Crowded).IsEqualTo(0.0);
        await Assert.That(walled.Crowded).IsGreaterThan(0.05);
        await Assert.That(walled.MostCrowded.Place.X).IsGreaterThan(5).And.IsLessThan(35);
        await Assert.That(walled.Crowded).IsEqualTo(walled.Stations.Average(station => station.Crowded));
    }
}
