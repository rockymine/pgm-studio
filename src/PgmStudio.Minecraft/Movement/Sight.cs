using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>
/// A straight line of sight through the world's blocks: whether an eye sees a target, and the first block that
/// stops it where it does not. What stops sight is the caller's predicate, so this answers the same over a built
/// world, a scanned one and a hand-made test column, and a block's look is never part of the answer.
///
/// <para>The line is walked one block at a time along every block it passes through. The eye's own block is never asked, and the line ends as soon as it enters
/// the target's box, so neither the eye's head nor the goal's own blocks stand in the way.</para>
/// </summary>
public static class Sight
{
    /// <summary>How far over the block a player stands on the eye is: a standing player's eye height.</summary>
    public const double EyeHeight = 1.62;

    /// <summary>The game's default field of view, in degrees across.</summary>
    public const double FieldOfView = 70;

    /// <summary>The eye of a player standing on the block whose top course is <paramref name="floorY"/> - 1, in
    /// column <paramref name="x"/>, <paramref name="z"/>: the middle of the column, <see cref="EyeHeight"/> over
    /// the course the player stands in.</summary>
    public static Vec3 EyeAt(int x, int floorY, int z) => new(x + 0.5, floorY + EyeHeight, z + 0.5);

    /// <summary>The middle of <paramref name="box"/>, the point an eye looks at to see it.</summary>
    public static Vec3 Middle(BlockCuboid box) =>
        new((box.MinX + box.MaxX) / 2.0, (box.MinY + box.MaxY) / 2.0, (box.MinZ + box.MaxZ) / 2.0);

    /// <summary>The first block on the line from <paramref name="eye"/> to the middle of <paramref name="target"/>
    /// that <paramref name="stopsSight"/> says an eye cannot see through, or null where the line reaches the box
    /// clear.</summary>
    public static (int X, int Y, int Z)? FirstBlocker(Vec3 eye, BlockCuboid target, Func<int, int, int, bool> stopsSight) =>
        FirstBlocker(eye, Middle(target), stopsSight, target);

    /// <summary>The first block on the line from <paramref name="eye"/> to <paramref name="to"/> that
    /// <paramref name="stopsSight"/> says an eye cannot see through, or null where the line is clear. The line ends
    /// early, clear, where it enters <paramref name="arrive"/>.</summary>
    public static (int X, int Y, int Z)? FirstBlocker(Vec3 eye, Vec3 to, Func<int, int, int, bool> stopsSight,
        BlockCuboid? arrive = null)
    {
        var delta = to - eye;
        var (x, y, z) = Column.BlockHolding(eye.X, eye.Y, eye.Z);
        var (endX, endY, endZ) = Column.BlockHolding(to.X, to.Y, to.Z);
        var (stepX, nextX, crossX) = Axis(eye.X, delta.X);
        var (stepY, nextY, crossY) = Axis(eye.Y, delta.Y);
        var (stepZ, nextZ, crossZ) = Axis(eye.Z, delta.Z);
        var steps = Math.Abs(endX - x) + Math.Abs(endY - y) + Math.Abs(endZ - z);
        for (var taken = 0; taken < steps; taken++)
        {
            if (nextX <= nextY && nextX <= nextZ) { x += stepX; nextX += crossX; }
            else if (nextY <= nextZ) { y += stepY; nextY += crossY; }
            else { z += stepZ; nextZ += crossZ; }
            if (arrive is { } box && box.Contains(x, y, z)) return null;
            if (stopsSight(x, y, z)) return (x, y, z);
        }
        return null;
    }

    /// <summary>Whether <paramref name="eye"/> sees <paramref name="target"/> along a clear line.</summary>
    public static bool Sees(Vec3 eye, BlockCuboid target, Func<int, int, int, bool> stopsSight) =>
        FirstBlocker(eye, target, stopsSight) is null;

    /// <summary>Whether a target at <paramref name="target"/> stands inside the view of an eye at
    /// <paramref name="eye"/> facing <paramref name="yaw"/> (the game's yaw, <see cref="Heading"/>): within half of
    /// <paramref name="fieldOfView"/> either side of where it faces, measured across the ground.</summary>
    public static bool InView(Vec3 eye, Vec3 target, double yaw, double fieldOfView = FieldOfView)
    {
        var toward = Heading.YawTo(eye.X, eye.Z, target.X, target.Z);
        var off = Math.Abs(((toward - yaw) % 360 + 540) % 360 - 180);
        return off <= fieldOfView / 2;
    }

    /// <summary>How many steps ahead on its way a walking player looks.</summary>
    public const int LookAhead = 4;

    /// <summary>What a player walking along <paramref name="places"/> sees of <paramref name="target"/>, place by place.</summary>
    /// <param name="stopsSight">Whether an eye cannot see through the block at a position.</param>
    public static IEnumerable<Glance> Along(IReadOnlyList<WalkPlace> places, int blocksPerCell, BlockCuboid target, Func<int, int, int, bool> stopsSight)
    {
        var run = Walk.Run(places, blocksPerCell);
        var total = Math.Max(run[^1], 0.01);
        var middle = Middle(target);
        for (var i = 0; i < places.Count; i++)
        {
            var eye = EyeAt(places[i].X, places[i].Y, places[i].Z);
            var next = places[Math.Min(i + LookAhead, places.Count - 1)];
            var ahead = next == places[i] ? middle : EyeAt(next.X, next.Y, next.Z);
            var facing = Heading.YawTo(eye.X, eye.Z, ahead.X, ahead.Z);
            var blocker = FirstBlocker(eye, target, stopsSight);
            yield return new Glance(places[i], run[i] / total, facing, blocker, blocker is null && InView(eye, middle, facing));
        }
    }

    /// <summary>One axis of the walk along the line: which way it steps, how far along the line its first block
    /// boundary lies, and how far along the line one whole block is, each as a share of the line.</summary>
    private static (int Step, double Next, double Cross) Axis(double start, double delta)
    {
        if (delta == 0) return (0, double.PositiveInfinity, double.PositiveInfinity);
        var step = delta > 0 ? 1 : -1;
        var boundary = delta > 0 ? Math.Floor(start) + 1 : Math.Floor(start);
        return (step, (boundary - start) / delta, Math.Abs(1 / delta));
    }
}
