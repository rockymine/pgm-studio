using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Houses;

/// <summary>Lays the roof of a house, column by column.</summary>
public static class RoofBuilder
{
    private const uint WearSeed = 0x5EA7;

    private readonly record struct RoofTop(BlockState Block, bool Slope, BlockState Hung);

    /// <summary>Lays the roof over every wing.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var column in house.Roof.Columns) Lay(house, blocks, StampParts.Roof, column, house.Body);
    }

    /// <summary>Lays one column of a roof: its whole courses, its top and the block hung under it.</summary>
    internal static void Lay(HouseDesign house, HouseBlocks blocks, string part, RoofColumn column, BuildingPlan ring)
    {
        var (at, spot, material, crown) = (column.At, column.Spot, column.Material, column.Crown);
        var run = spot.Roof.RidgeAlongX ? GridBoundary.RunAlongX : GridBoundary.RunAlongZ;
        var half = spot.Half;
        var stair = !half && column.Slab < 0 && house.Style.Roof.InStairs ? StairTop(house, blocks, column) : null;
        for (var y = column.From; y < crown; y++) blocks.Put(part, at, y, material, ring, run: run);
        if (crown < column.Lowest) return;

        var slab = half ? SlabOf(house, blocks, column) : default;
        if (half) blocks.Set(part, at, crown, slab);
        else if (stair is not { } top) blocks.Put(part, at, crown, material, ring, run: run);
        else if (!top.Slope || !Worn(house, blocks, column, crown)) blocks.Set(part, at, crown, top.Block);
        else if (IsBody(house, material)) blocks.Put(part, at, crown, material, ring, run: run);
        else blocks.Set(part, at, crown, CutSlab(blocks, column) ?? top.Block);

        if (Hung(house, blocks, column, stair, half ? slab : null) is { } hung) blocks.Set(part, at, crown - 1, hung);
    }

    private static BlockState? Hung(HouseDesign house, HouseBlocks blocks, RoofColumn column, RoofTop? stair, BlockState? slab)
    {
        var (at, under) = (column.At, column.Crown - 1);
        if (!column.Hangs || column.Spot.Riser != 1 || under < column.Lowest || under <= 0 || !blocks.IsClear(at, under)) return null;
        if (stair is not { Slope: false } && !Worn(house, blocks, column, column.Crown) && Worn(house, blocks, column, under)) return null;
        if (stair is { Slope: false } ridge) return ridge.Hung;
        if (!column.Spot.StepsDown) return null;
        return stair?.Hung ?? (slab is { } course ? new BlockState(course.Id, course.Data | Blocks.SlabUpperHalf) : null);
    }

    private static RoofTop? StairTop(HouseDesign house, HouseBlocks blocks, RoofColumn column)
    {
        var spot = column.Spot;
        var stair = StairOf(house, blocks, column);
        if ((spot.Upslope ?? spot.RidgePartner) is { } up)
            return new RoofTop(new(stair, BlockGeometry.Stair(up)), spot.Upslope is not null,
                new(stair, BlockGeometry.Stair(up.Opposite(), upsideDown: true)));
        return spot.OnRidge && CutSlab(blocks, column) is { } slab
            ? new RoofTop(slab, false, new(stair, BlockGeometry.Stair(spot.NearerEnd.Opposite(), upsideDown: true)))
            : null;
    }

    private static int StairOf(HouseDesign house, HouseBlocks blocks, RoofColumn column)
    {
        if (IsBody(house, column.Material)) return house.Style.Roof.Stair;
        var block = blocks.Resolve(column.Material, column.At, column.Crown);
        return Blocks.StairOf(block.Id, block.Data) ?? house.Style.Roof.Stair;
    }

    private static BlockState SlabOf(HouseDesign house, HouseBlocks blocks, RoofColumn column) =>
        (IsBody(house, column.Material) ? null : CutSlab(blocks, column))
        ?? new BlockState(column.Slab, BlockGeometry.Slab(house.Style.Roof.SlabData, upper: false));

    private static BlockState? CutSlab(HouseBlocks blocks, RoofColumn column)
    {
        var block = blocks.Resolve(column.Material, column.At, column.Crown);
        return Blocks.SlabOf(block.Id, block.Data) is { } slab ? slab : null;
    }

    private static bool IsBody(HouseDesign house, TerrainMaterial material) => ReferenceEquals(material, house.Style.Roof.Body);

    private static bool Worn(HouseDesign house, HouseBlocks blocks, RoofColumn column, int y) =>
        house.Style.Roof.Wear > 0 && HouseBlocks.Noise(column.At, y, WearSeed) < house.Style.Roof.Wear;
}
