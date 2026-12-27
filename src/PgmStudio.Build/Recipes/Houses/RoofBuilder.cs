using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the roof of a house, column by column.</summary>
public static class RoofBuilder
{
    private readonly record struct RoofTop(BlockState Block, bool Slope, BlockState Hung);

    private static readonly BlockState Slab = new(Blocks.WoodenSlab, BlockGeometry.Slab(0, upper: false));
    private static readonly BlockState HungSlab = new(Blocks.WoodenSlab, BlockGeometry.Slab(0, upper: true));

    /// <summary>Lays the roof over every wing.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var column in house.Roof.Columns) Lay(house, blocks, column, house.Body);
    }

    /// <summary>Lays one column of a roof: its whole courses, its top and the block hung under it.</summary>
    internal static void Lay(HouseDesign house, HouseBlocks blocks, RoofColumn column, BuildingPlan ring)
    {
        var (at, spot, crown) = (column.At, column.Spot, column.Crown);
        var half = spot.Half;
        var stair = !half && column.Slab < 0 && house.Style.Roof.InStairs ? StairTop(blocks, column) : null;
        for (var y = column.From; y < crown; y++) blocks.Put(column.Part, at, y, column.Material, ring, run: spot.Roof.RidgeRun);
        if (crown < column.Lowest) return;

        if (half) blocks.Set(column.Part, at, crown, Slab);
        else if (stair is not { } top) blocks.Put(column.Part, at, crown, column.Material, ring, run: spot.Roof.RidgeRun);
        else blocks.Set(column.Part, at, crown, top.Block);

        if (Hung(blocks, column, stair) is { } hung) blocks.Set(column.Part, at, crown - 1, hung);
    }

    private static BlockState? Hung(HouseBlocks blocks, RoofColumn column, RoofTop? stair)
    {
        var (at, under) = (column.At, column.Crown - 1);
        if (!column.Hangs || column.Spot.Riser != 1 || under < column.Lowest || under <= 0 || !blocks.IsClear(at, under)) return null;
        if (stair is { Slope: false } ridge) return ridge.Hung;
        if (!column.Spot.StepsDown) return null;
        return stair?.Hung ?? (column.Spot.Half ? HungSlab : null);
    }

    private static RoofTop? StairTop(HouseBlocks blocks, RoofColumn column)
    {
        var spot = column.Spot;
        if ((spot.Upslope ?? spot.RidgePartner) is { } up)
            return new RoofTop(Stair(up), spot.Upslope is not null, Stair(up.Opposite(), upsideDown: true));
        return spot.OnRidge && IsCut(blocks, column) ? new RoofTop(Slab, false, Stair(spot.NearerEnd.Opposite(), upsideDown: true)) : null;
    }

    private static BlockState Stair(Side toward, bool upsideDown = false) => new(Blocks.OakStairs, BlockGeometry.Stair(toward, upsideDown));

    private static bool IsCut(HouseBlocks blocks, RoofColumn column)
    {
        var block = blocks.Resolve(column.Material, column.At, column.Crown);
        return Blocks.SlabOf(block.Id, block.Data) is not null;
    }
}
