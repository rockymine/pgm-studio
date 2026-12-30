using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>Which lava of a list of blocks the blocks about it hold.</summary>
public static class HeldLava
{
    private static readonly (int X, int Y, int Z)[] Faces = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0)];

    /// <summary>Whether a block is lava.</summary>
    public static bool IsLava(int id) => id is Blocks.Lava or Blocks.StationaryLava;

    /// <summary>The lava blocks with a side or the bottom open, a block that is walked through leaving it open.</summary>
    public static int Open(IReadOnlyCollection<(BlockPlace At, int Id)> blocks)
    {
        var holding = blocks.Where(block => IsLava(block.Id) || block.Id != Blocks.Air && !BlockGroups.SegmentExclude(block.Id))
            .Select(block => block.At).ToHashSet();
        return blocks.Count(block => IsLava(block.Id)
            && Faces.Any(face => !holding.Contains((block.At.X + face.X, block.At.Y + face.Y, block.At.Z + face.Z))));
    }
}
