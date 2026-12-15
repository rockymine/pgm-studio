using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>The ways into the ground round a goal: one all round in the open, one per door in a walled room,
/// each as wide as its opening.</summary>
public sealed class GoalWaysTests
{
    private const int Floor = 64;
    private static readonly BlockCuboid Goal = BlockCuboid.FromLast(10, 66, 10, 10, 67, 10);

    private static WalkGround Plate(Func<int, int, bool> keep)
    {
        var places = (from x in Enumerable.Range(0, 21) from z in Enumerable.Range(0, 21)
                      where keep(x, z) select new WalkPlace(x, z, Floor)).ToHashSet();
        return new WalkGround(places, new HashSet<WalkPlace>(), Cells.BoundingBox(places.Select(p => p.Cell).ToHashSet()));
    }

    private static bool Wall(int x, int z) => Math.Max(Math.Abs(x - 10), Math.Abs(z - 10)) == 5;

    [Test]
    public async Task A_goal_in_the_open_has_one_way_in_all_round()
    {
        var ways = GoalWays.Of(Goal, new WalkPlace(10, 10, Floor), Plate((_, _) => true));
        await Assert.That(ways.Count).IsEqualTo(1);
        await Assert.That(ways[0].Width).IsEqualTo(36);
    }

    [Test]
    public async Task A_walled_room_has_one_way_in_per_door_as_wide_as_the_door()
    {
        bool Door(int x, int z) => (x == 5 && z is >= 9 and <= 11) || (x == 15 && z is >= 10 and <= 11);
        var ways = GoalWays.Of(Goal, new WalkPlace(10, 10, Floor), Plate((x, z) => !Wall(x, z) || Door(x, z)));
        await Assert.That(ways.Select(way => way.Width)).IsEquivalentTo([3, 2]);
        await Assert.That(ways[0].Middle.X).IsEqualTo(5);
        await Assert.That(ways.Any(way => way.Bridged)).IsFalse();
    }

    [Test]
    public async Task A_sealed_room_has_no_way_in()
    {
        var ways = GoalWays.Of(Goal, new WalkPlace(10, 10, Floor), Plate((x, z) => !Wall(x, z)));
        await Assert.That(ways).IsEmpty();
    }
}
