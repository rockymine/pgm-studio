using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Tests.Movement;

public sealed class WalkBreadthTests
{
    private const int Floor = 64;

    private static WalkGround Sloped(Func<int, int, int> height) => new((from x in Enumerable.Range(-10, 40) from z in Enumerable.Range(-10, 40)
        select new WalkPlace(x, z, height(x, z))).ToHashSet(), new HashSet<WalkPlace>(), ColumnRect.FromSize(-10, -10, 40, 40));

    private static List<WalkPlace> Way(int slant) => [.. Enumerable.Range(0, 20).Select(step => new WalkPlace(step, step * slant, Floor))];

    [Test]
    public async Task A_ridge_is_one_block_across_and_a_plain_or_a_hillside_reaches_out_on_both_sides()
    {
        await Assert.That(WalkGrade.Breadth(Way(0), 10, Sloped((_, z) => z == 0 ? Floor : Floor - 2))).IsEqualTo(1);
        await Assert.That(WalkGrade.Breadth(Way(0), 10, Sloped((_, _) => Floor))).IsEqualTo(2 * WalkGrade.BreadthReach + 1);
        await Assert.That(WalkGrade.Breadth(Way(0), 10, Sloped((_, z) => Floor + z))).IsEqualTo(2 * WalkGrade.BreadthReach + 1);
    }

    [Test]
    public async Task A_ledge_on_one_side_ends_that_side_alone()
        => await Assert.That(WalkGrade.Breadth(Way(0), 10, Sloped((_, z) => z <= 1 ? Floor : Floor + 3))).IsEqualTo(WalkGrade.BreadthReach + 2);

    [Test]
    public async Task A_diagonal_way_counts_blocks_of_distance_not_columns()
        => await Assert.That(WalkGrade.Breadth(Way(1), 10, Sloped((_, _) => Floor))).IsEqualTo(7);
}
