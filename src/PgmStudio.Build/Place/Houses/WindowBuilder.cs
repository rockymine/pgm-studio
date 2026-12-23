using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Houses;

/// <summary>Cuts the windows of a house, storey by storey.</summary>
public static class WindowBuilder
{
    /// <summary>Cuts every window its walls hold, clear of the doorways and the bay posts.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var storey in house.Storeys)
            foreach (var seat in HouseWindows.Seats(
                storey.Windows, storey.Plan.Segments, storey.Style.Headroom, storey == house.Storeys[0] ? house.Openings : null,
                house.Reflected, Hosts(storey, blocks), storey.Bays.Count == 0 ? null : storey.NearBay))
                Cut(blocks, StampParts.Window, seat, storey.Windows, storey.FloorY);
    }

    /// <summary>Lays one window under a part, its sill counted up from <paramref name="floorY"/>.</summary>
    internal static void Cut(HouseBlocks blocks, string part, WindowSeat seat, WindowStyle windows, int floorY)
    {
        foreach (var block in HouseWindows.Cut(seat, windows, floorY))
            blocks.Set(part, new Column(block.X, block.Z), block.Y, new BlockState(block.Id, block.Data));
    }

    private static Func<WallSegment, int, bool>? Hosts(HouseStorey storey, HouseBlocks blocks)
    {
        var windows = storey.Windows;
        if (windows.HostBlock < 0) return null;
        var course = Math.Max(1, windows.Sill);
        var (material, depth) = storey.Wall.At(course - 1);
        return (wall, along) => blocks.Resolve(material, wall[along], storey.FloorY + course, storey.Plan, depth)
            == new BlockState(windows.HostBlock, windows.HostData);
    }
}
