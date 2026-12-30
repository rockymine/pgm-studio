using PgmStudio.Geom;

using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>A sight line stops at the first block the predicate names, ends clear at its target's box, and a
/// view holds half the field of view either side of where the eye faces.</summary>
public sealed class SightTests
{
    private static readonly BlockCuboid Goal = BlockCuboid.FromLast(10, 64, 0, 10, 64, 0);
    private static readonly Vec3 Eye = Sight.EyeAt(0, 63, 0);

    [Test]
    [Arguments(4, 63, true)]
    [Arguments(6, 63, false)]
    [Arguments(2, 65, true)]
    public async Task A_block_is_touched_within_the_players_reach_of_the_eye(int x, int y, bool touched) =>
        await Assert.That(Sight.Touches(Eye, (x, y, 0), (_, _, _) => false)).IsEqualTo(touched);

    [Test]
    public async Task A_block_behind_another_is_not_touched()
    {
        bool Wall(int x, int y, int z) => x == 2;
        await Assert.That(Sight.Touches(Eye, (4, 63, 0), Wall)).IsFalse();
    }

    [Test]
    public async Task An_empty_world_hides_nothing()
    {
        await Assert.That(Sight.Sees(Eye, Goal, (_, _, _) => false)).IsTrue();
    }

    [Test]
    public async Task A_wall_between_eye_and_goal_is_the_first_blocker()
    {
        bool Wall(int x, int y, int z) => x is 4 or 7 && y is >= 60 and <= 70;
        await Assert.That(Sight.FirstBlocker(Eye, Goal, Wall)).IsEqualTo((4, 64, 0));
    }

    [Test]
    public async Task The_goal_box_and_the_eye_block_never_hide_the_goal()
    {
        // Every block solid: the eye's own block and the goal's box are never asked, so only blocks between
        // them can stop the line.
        var neighbours = BlockCuboid.FromLast(1, 64, 0, 10, 64, 0);
        await Assert.That(Sight.Sees(Eye, neighbours, (_, _, _) => true)).IsTrue();
    }

    [Test]
    public async Task A_wall_behind_the_goal_does_not_stop_the_line()
    {
        bool Behind(int x, int y, int z) => x >= 11;
        await Assert.That(Sight.Sees(Eye, Goal, Behind)).IsTrue();
    }

    [Test]
    public async Task A_ceiling_over_a_level_line_does_not_stop_it()
    {
        bool Ceiling(int x, int y, int z) => y == 66;
        await Assert.That(Sight.Sees(Eye, Goal, Ceiling)).IsTrue();
    }

    [Test]
    public async Task A_line_rising_to_a_high_goal_meets_the_ceiling()
    {
        var high = BlockCuboid.FromLast(10, 80, 0, 10, 80, 0);
        bool Ceiling(int x, int y, int z) => y == 66;
        var blocker = Sight.FirstBlocker(Eye, high, Ceiling);
        await Assert.That(blocker is { Y: 66 }).IsTrue();
    }

    [Test]
    public async Task Every_block_the_line_visits_is_one_step_from_the_last()
    {
        var visited = new List<BlockPlace>();
        var far = BlockCuboid.FromLast(-17, 71, 23, -17, 71, 23);
        Sight.FirstBlocker(Eye, far, (x, y, z) => { visited.Add((x, y, z)); return false; });
        var previous = (X: 0, Y: 64, Z: 0);
        foreach (var block in visited)
        {
            var moved = Math.Abs(block.X - previous.X) + Math.Abs(block.Y - previous.Y) + Math.Abs(block.Z - previous.Z);
            await Assert.That(moved).IsEqualTo(1);
            previous = block;
        }
        await Assert.That(far.Contains(previous.X, previous.Y, previous.Z)).IsFalse();
        await Assert.That(Math.Abs(previous.X + 17) + Math.Abs(previous.Y - 71) + Math.Abs(previous.Z - 23)).IsEqualTo(1);
    }

    [Test]
    [Arguments(0.0, true)]     // facing +Z, straight at it
    [Arguments(30.0, true)]    // turned 30 degrees, inside half of 70
    [Arguments(-34.0, true)]
    [Arguments(40.0, false)]   // turned past 35
    [Arguments(180.0, false)]  // facing away
    public async Task A_target_is_in_view_within_half_the_field_either_side(double yaw, bool inView)
    {
        var ahead = new Vec3(0.5, 65, 20.5);
        await Assert.That(Sight.InView(new Vec3(0.5, 65, 0.5), ahead, yaw)).IsEqualTo(inView);
    }

    [Test]
    public async Task The_view_wraps_round_the_half_turn()
    {
        // Facing -Z is yaw 180 or -180; a target just either side of north is in view from both.
        var north = new Vec3(1.5, 65, -20.5);
        await Assert.That(Sight.InView(new Vec3(0.5, 65, 0.5), north, 180)).IsTrue();
        await Assert.That(Sight.InView(new Vec3(0.5, 65, 0.5), north, -180)).IsTrue();
    }
}
