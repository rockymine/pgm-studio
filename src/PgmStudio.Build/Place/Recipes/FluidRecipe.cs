using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds channels, pools and basins of water or lava.</summary>
public static class FluidRecipe
{
    /// <summary>What a fluid opens, its bed, the fluid, its bank and its falls, a body at a time.</summary>
    public static Stamp Build(FluidSettings settings)
    {
        LaidBlock Banked(FluidBody body, Column at, int course)
        {
            var (id, data) = body.Bank!.Resolve(new BucketContext(at.X, course, at.Z, TerrainBucket.Surface, 0) { Sample = settings.SampleOf(at.X, at.Z) });
            return new LaidBlock(at.X, course, at.Z, id, data);
        }
        static IEnumerable<BlockPlace> Courses(Column at, int from, int to) => Enumerable.Range(from, Math.Max(0, to - from + 1)).Select(y => new BlockPlace(at.X, y, at.Z));

        var parts = settings.Bodies.SelectMany(body => new[]
        {
            StampPart.Of(StampParts.Opened, body.Columns.SelectMany(column => Courses(column.At, column.Floor, column.Ground)), Blocks.Air),
            new StampPart(StampParts.Bed, body.Bank is null ? []
                : [.. body.Columns.Where(column => column.Bed is >= 1 && column.Bed <= column.Ground).Select(column => Banked(body, column.At, column.Bed!.Value))]),
            StampPart.Of(StampParts.Fluid, body.Columns.SelectMany(column => Courses(column.At, column.Floor, column.Line)), settings.Fluid) with
            {
                Masks = Placer.Into(Writes.Yield),
            },
            new StampPart(StampParts.Bank, body.Bank is null ? [] : [.. body.Shore.Select(shore => Banked(body, shore.At, shore.Course))]),
        });
        return new Stamp([.. parts.Prepend(new StampPart(StampParts.Bed, settings.Bared))
            .Append(new StampPart(StampParts.Bed, settings.Ruled))
            .Append(StampPart.Of(StampParts.Fall, settings.Falls, Blocks.FallingWater)).Where(part => part.Blocks.Count > 0)]);
    }
}
