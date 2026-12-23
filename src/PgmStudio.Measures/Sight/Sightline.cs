using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>Whether an eye sees a subject, read as one line to its box crossing no sight-stopping block.</summary>
public static class Sightline
{
    /// <summary>Whether a player standing at <paramref name="seat"/> sees the subject, or null where nothing is built to look through.</summary>
    public static bool? Sees(Space space, WalkPlace seat, Subject subject) =>
        space.World is { } world && Extent.Box(space.Record, subject) is { } box
            ? Sight.Sees(Sight.EyeAt(seat.X, seat.Y, seat.Z), box,
                (x, y, z) => Stops(world, x, y, z))
            : null;

    /// <summary>Whether the block at x, y, z stops a player's eye.</summary>
    public static bool Stops(IBlockSource world, int x, int y, int z) => BlockRead.Of(world, x, y, z).StopsSight;
}
