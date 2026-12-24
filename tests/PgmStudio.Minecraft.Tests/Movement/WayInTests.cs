using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Tests.Movement;

public sealed class WayInTests
{
    private const int Floor = 64;
    private static readonly BlockCuboid Goal = BlockCuboid.FromLast(10, 66, 10, 10, 67, 10);
    private static readonly WalkPlace Seat = new(10, 10, Floor);

    private static WalkGround Plate(Func<int, int, bool> keep, Func<int, int, bool>? overVoid = null)
    {
        var places = (from x in Enumerable.Range(0, 21) from z in Enumerable.Range(0, 21) where keep(x, z) select new WalkPlace(x, z, Floor)).ToLookup(place => overVoid?.Invoke(place.X, place.Z) == true);
        return new WalkGround(places[false].ToHashSet(), places[true].ToHashSet(), ColumnRect.FromSize(0, 0, 21, 21)) { Jumps = true };
    }

    private static bool Wall(int x, int z) => Math.Max(Math.Abs(x - 10), Math.Abs(z - 10)) == 5;

    [Test]
    public async Task A_goal_in_the_open_has_one_way_in_all_round()
    {
        var ways = WayIn.Into(Goal, Seat, Plate((_, _) => true));
        await Assert.That(ways.Single().Width).IsEqualTo(36);
        await Assert.That(ways.Single().Bridged).IsFalse();
    }

    [Test]
    public async Task A_walled_room_has_one_way_in_per_door_as_wide_as_the_door_widest_first()
    {
        bool Door(int x, int z) => (x == 5 && z is >= 9 and <= 11) || (x == 15 && z is 10 or 11);
        var ways = WayIn.Into(Goal, Seat, Plate((x, z) => !Wall(x, z) || Door(x, z)));
        await Assert.That(ways.Select(way => way.Width).SequenceEqual([3, 2])).IsTrue();
        await Assert.That(ways[0].Middle).IsEqualTo(new WalkPlace(5, 10, Floor));
    }

    [Test]
    public async Task A_sealed_room_has_no_way_in()
        => await Assert.That(WayIn.Into(Goal, Seat, Plate((x, z) => !Wall(x, z)))).IsEmpty();

    [Test]
    public async Task Two_doors_a_jump_apart_are_two_ways_in()
    {
        var ways = WayIn.Into(Goal, Seat, Plate((x, z) => !Wall(x, z) || (x == 5 && z is 8 or 11)));
        await Assert.That(ways.Select(way => way.Width)).IsEquivalentTo([1, 1]);
    }

    [Test]
    public async Task A_way_in_over_void_is_bridged_and_one_partly_over_ground_is_not()
    {
        await Assert.That(WayIn.Into(Goal, Seat, Plate((_, _) => true, Wall)).Single().Bridged).IsTrue();
        await Assert.That(WayIn.Into(Goal, Seat, Plate((_, _) => true, (x, z) => Wall(x, z) && x < 10)).Single().Bridged).IsFalse();
    }
}
