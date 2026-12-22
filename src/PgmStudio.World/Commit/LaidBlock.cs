using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>One block a piece lays: where, and what it sets there.</summary>
public readonly record struct LaidBlock(int X, int Y, int Z, int Id, int Data)
{
    /// <summary>The block as <paramref name="frame"/> sets it down, raised by <paramref name="floor"/> of its map column.</summary>
    public LaidBlock At(Frame frame, Func<Column, int> floor)
    {
        var column = frame.ToMap((X, Z));
        return new LaidBlock(column.X, floor(column) + Y, column.Z, Id, BlockGeometry.Turned(Id, Data, frame.Turn));
    }
}
