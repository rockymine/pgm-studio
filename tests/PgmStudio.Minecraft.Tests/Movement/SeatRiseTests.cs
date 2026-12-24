using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

public sealed class SeatRiseTests
{
    private const int Floor = 64;

    private static SeatRise Rise(int top, Func<int, int, bool>? empty = null) => SeatRise.Of(BlockCuboid.FromLast(0, top + 2, 0, 0, top + 3, 0), new WalkPlace(1, 0, top),
        new WalkGround((from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41) where empty?.Invoke(x, z) != true
            select new WalkPlace(x, z, Math.Abs(x) <= 2 && Math.Abs(z) <= 2 ? top : Floor)).ToHashSet(), new HashSet<WalkPlace>(), ColumnRect.FromSize(-20, -20, 41, 41)));

    [Test]
    public async Task A_goal_on_a_pillar_stands_high_over_the_ground_round_it()
        => await Assert.That(Rise(Floor + 12)).IsEqualTo(new SeatRise(12, 56.0 / 80, 0, 9 * 9 - 1, 24)).Because("the pillar's top is 5 by 5, the box's column left out");

    [Test]
    public async Task A_goal_on_a_plain_stands_level()
        => await Assert.That(Rise(Floor)).IsEqualTo(new SeatRise(0, 0, 0, 80, 80));

    [Test]
    public async Task Void_beside_a_goal_counts_as_fallen_and_not_as_a_drop()
        => await Assert.That(Rise(Floor, (x, _) => x == 4)).IsEqualTo(new SeatRise(0, 9.0 / 80, 9.0 / 80, 80, 71));
}
