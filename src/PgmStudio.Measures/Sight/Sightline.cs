using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>Whether an eye sees a subject, read as one line to its box crossing no sight-stopping block.</summary>
public static class Sightline
{
    /// <summary>Whether a player standing at <paramref name="seat"/> sees the subject, or null where nothing is built to look through.</summary>
    public static bool? Sees(Space space, WalkPlace seat, Subject subject) =>
        space.World is { } world && Extent.Box(space.Record, subject) is { } box
            ? Sight.Sees(Sight.EyeAt(seat.X, seat.Y, seat.Z), box, Stops(world))
            : null;

    /// <summary>The question whether the block at x, y, z stops a player's eye.</summary>
    public static Func<int, int, int, bool> Stops(IBlockSource world) => (x, y, z) => BlockRead.Of(world, x, y, z).StopsSight;

    /// <summary>The question whether the block at x, y, z stops a player's hand.</summary>
    public static Func<int, int, int, bool> StopsHand(IBlockSource world) => (x, y, z) => BlockRead.Of(world, x, y, z).StopsHand;
}
