using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Fluids;

/// <summary>Builds channels, pools and basins of water or lava.</summary>
public static class FluidRecipe
{
    /// <summary>What a fluid bares of grass, what it opens, the fluid and its falls.</summary>
    public static Stamp Build(FluidSettings settings)
    {
        static IEnumerable<BlockPlace> Courses(Column at, int from, int to) => Enumerable.Range(from, Math.Max(0, to - from + 1)).Select(y => new BlockPlace(at.X, y, at.Z));

        StampPart[] parts =
        [
            new(StampParts.Bed, settings.Bared),
            StampPart.Of(StampParts.Opened, settings.Columns.SelectMany(column => Courses(column.At, column.Floor, column.Ground)), Blocks.Air),
            StampPart.Of(StampParts.Fluid, settings.Columns.SelectMany(column => Courses(column.At, column.Floor, column.Line)), settings.Fluid) with
            {
                Masks = Placer.Into(Writes.Yield),
            },
            StampPart.Of(StampParts.Fall, settings.Falls, Blocks.FallingWater),
        ];
        return new Stamp([.. parts.Where(part => part.Blocks.Count > 0)]);
    }
}
