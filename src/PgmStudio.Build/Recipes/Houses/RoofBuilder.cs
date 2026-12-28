using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the roof of a house, column by column.</summary>
public static class RoofBuilder
{
    private readonly record struct RoofTop(BlockState Block, bool Slope, BlockState Hung);

    /// <summary>Lays the roof over every wing.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var column in house.Roof.Columns) Lay(house, blocks, column);
    }

    /// <summary>Lays one column of a roof: its whole courses, its top and the block hung under it.</summary>
    internal static void Lay(HouseDesign house, HouseBlocks blocks, RoofColumn column)
    {
        var (at, spot, crown) = (column.At, column.Spot, column.Crown);
        var stair = !spot.Half && column.Laid == RoofLaid.Stairs ? StairTop(column, house.Style.Roof.RidgeSlab) : null;
        for (var y = column.From; y < crown; y++) blocks.Set(column.Part, at, y);
        if (crown < column.Lowest) return;

        blocks.Set(column.Part, at, crown, spot.Half ? HouseOak.Slab(upper: false) : stair?.Block ?? HouseOak.Plank);
        if (Hung(blocks, column, stair) is { } hung) blocks.Set(column.Part, at, crown - 1, hung);
    }

    private static BlockState? Hung(HouseBlocks blocks, RoofColumn column, RoofTop? stair)
    {
        var (at, under) = (column.At, column.Crown - 1);
        if (!column.Hangs || column.Spot.Riser != 1 || under < column.Lowest || under <= 0 || !blocks.IsClear(at, under)) return null;
        if (stair is { Slope: false } ridge) return ridge.Hung;
        if (!column.Spot.StepsDown) return null;
        return stair?.Hung ?? (column.Spot.Half ? HouseOak.Slab(upper: true) : null);
    }

    private static RoofTop? StairTop(RoofColumn column, bool cut)
    {
        var spot = column.Spot;
        if ((spot.Upslope ?? spot.RidgePartner) is { } up)
            return new RoofTop(HouseOak.Stair(up), spot.Upslope is not null, HouseOak.Stair(up.Opposite(), upsideDown: true));
        return spot.OnRidge && cut ? new RoofTop(HouseOak.Slab(upper: false), false, HouseOak.Stair(spot.NearerEnd.Opposite(), upsideDown: true)) : null;
    }
}
