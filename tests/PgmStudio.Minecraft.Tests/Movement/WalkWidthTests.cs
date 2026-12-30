using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>A wide way enters only free squares, and climbs a narrow top that drops on both sides.</summary>
public sealed class WalkWidthTests
{
    private const int Long = 40;

    private static WalkGround Ground(Func<int, int, int?> height)
    {
        var places = new HashSet<WalkPlace>(from x in Enumerable.Range(0, Long)
                                            from z in Enumerable.Range(0, 8)
                                            where height(x, z) is not null
                                            select new WalkPlace(x, z, height(x, z)!.Value));
        return new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, Long, 8));
    }

    private static WalkPath? Way(WalkGround ground, int wide)
    {
        var (from, to) = (new WalkPlace(0, 3, 1), new WalkPlace(Long - 1, 3, 1));
        return Walk.Between(from, to, WalkWidth.Narrowed(ground, wide, Player.Height, [from, to]), WalkAim.Reach);
    }

    [Test]
    [Arguments(1, true)]
    [Arguments(4, false)]
    public async Task A_neck_one_block_wide_stops_a_wide_way(int wide, bool found)
    {
        var ground = Ground((x, z) => x == 20 && z != 3 ? null : 1);

        await Assert.That(Way(ground, wide) is not null).IsEqualTo(found);
    }

    [Test]
    public async Task A_wall_that_drops_on_both_sides_is_climbed()
    {
        var path = Way(Ground((x, _) => x == 20 ? 4 : 1), 4);

        await Assert.That(path).IsNotNull();
        await Assert.That(path!.Cost.Blocks).IsEqualTo(2);
    }

    [Test]
    public async Task A_plain_step_of_two_is_not_climbed()
    {
        var ground = Ground((x, _) => x < 20 ? 1 : 3);
        var (from, to) = (new WalkPlace(0, 3, 1), new WalkPlace(Long - 1, 3, 3));

        await Assert.That(Walk.Between(from, to, WalkWidth.Narrowed(ground, 4, Player.Height, [from, to]))).IsNull();
        await Assert.That(Walk.Between(from, to, WalkWidth.Narrowed(ground, 1, Player.Height, [from, to]))).IsNotNull();
    }

    [Test]
    [Arguments(2, true)]
    [Arguments(3, true)]
    [Arguments(4, false)]
    public async Task A_wide_way_drops_as_far_as_a_player_falls_unharmed(int drop, bool found)
    {
        var ground = Ground((x, _) => x < 20 ? 1 + drop : 1);
        var (from, to) = (new WalkPlace(0, 3, 1 + drop), new WalkPlace(Long - 1, 3, 1));

        await Assert.That(Walk.Between(from, to, WalkWidth.Narrowed(ground, 4, Player.Height, [from, to])) is not null).IsEqualTo(found);
    }

    [Test]
    public async Task The_width_of_a_place_is_the_widest_free_square_through_it()
    {
        var ground = Ground((x, z) => x == 20 && z is not (3 or 4) ? null : 1);

        await Assert.That(WalkWidth.Across(ground, new WalkPlace(20, 3, 1), Player.Height, 8)).IsEqualTo(2);
        await Assert.That(WalkWidth.Across(ground, new WalkPlace(5, 3, 1), Player.Height, 8)).IsEqualTo(8);
    }

    [Test]
    public async Task A_bridge_across_the_void_is_as_wide_as_asked_whatever_levels_it_takes()
    {
        var places = new HashSet<WalkPlace>([new(0, 0, 1), new(1, 0, 1), new(0, 1, 6), new(1, 1, 6)]);
        var bridged = new WalkGround(new HashSet<WalkPlace>(), places, ColumnRect.FromSize(0, 0, 2, 2));

        await Assert.That(WalkWidth.Free(bridged, 2, Player.Height)).IsEquivalentTo(places);
    }
}
