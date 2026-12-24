using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Overlay;

/// <summary>Paving and paint along a drawn line, laid into the top of the ground.</summary>
public static class StrokeOverlay
{
    private static readonly OwnerMask OnGround = new([.. PieceKinds.Paved, null]);
    private static readonly BlockMask OnDryGround = new([.. BlockGroups.Named(BlockGroups.Water)!.Blocks, .. BlockGroups.Named(BlockGroups.Lava)!.Blocks], Not: true);

    /// <summary>The overlay of a stroke and of each of its copies.</summary>
    public static IEnumerable<GroundCover> Of(DressingSite site, PropCopies<StrokeProp> copies)
    {
        var (context, path) = (site.Context, copies.Prop);
        var ground = context.GroundFor(path);
        var brushed = StrokeFill.Cells(path.Points, path.Radius, path.Style, path.Coverage, path.Seed, path.Wander, path.WanderLength, path.Ends).ToList();
        return copies.Pieces.Zip(copies.Carries, (piece, carry) =>
        {
            var cells = brushed.Select(carry.ToMap).ToList();
            return new GroundCover(piece, cells, ground, [new([OnGround, OnDryGround], position => [Paved(path, position, carry.Turn)])],
                path.ClaimsGround ? StampParts.Paving : null) { Masks = [context.Where(cells, kept => kept != KeepOut.Structure)] };
        });
    }

    private static BlockState Paved(StrokeProp path, in MaskPosition position, Geom.Turn turn)
    {
        var (id, data) = path.Pave.Resolve(new BucketContext(position.Cell.X, position.Y, position.Cell.Z, TerrainBucket.Surface, position.Depth)
            { Sample = position.Sample, Turn = turn });
        return new BlockState(id, data);
    }
}
