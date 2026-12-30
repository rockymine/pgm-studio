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
    /// <summary>The game's default field of view, in degrees across.</summary>
    public const double FieldOfView = 70;

    /// <summary>The eye of a player standing in a column, with <paramref name="floorY"/> the course their feet are in.</summary>
    public static Vec3 EyeAt(int x, int floorY, int z) => new Column(x, z).At(floorY + Player.EyeHeight);

    /// <summary>The first sight-stopping block between <paramref name="eye"/> and the middle of <paramref name="target"/>, or null.</summary>
    public static BlockPlace? FirstBlocker(Vec3 eye, BlockCuboid target, Func<int, int, int, bool> stopsSight) =>
        FirstBlocker(eye, target.Middle(), stopsSight, target);

    /// <summary>The first sight-stopping block on the line, or null; the line ends where it enters <paramref name="arrive"/>.</summary>
    public static BlockPlace? FirstBlocker(Vec3 eye, Vec3 to, Func<int, int, int, bool> stopsSight,
        BlockCuboid? arrive = null)
    {
        foreach (var (x, y, z) in eye.BlocksTo(to))
        {
            if (arrive is { } box && box.Contains(x, y, z)) return null;
            if (stopsSight(x, y, z)) return (x, y, z);
        }
        return null;
    }

    /// <summary>Whether a player with the eye at <paramref name="eye"/> can reach <paramref name="block"/>: near enough, with nothing before it.</summary>
    public static bool Touches(Vec3 eye, BlockPlace block, Func<int, int, int, bool> stopsSight)
    {
        var (x, y, z) = block;
        var across = Math.Clamp(eye.X, x, x + 1) - eye.X;
        var up = Math.Clamp(eye.Y, y, y + 1) - eye.Y;
        var along = Math.Clamp(eye.Z, z, z + 1) - eye.Z;
        return across * across + up * up + along * along <= Player.Reach * Player.Reach
            && Sees(eye, BlockCuboid.FromLast(x, y, z, x, y, z), stopsSight);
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
        var middle = target.Middle();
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
}
