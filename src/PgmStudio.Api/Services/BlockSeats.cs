using PgmStudio.Contracts;
using PgmStudio.Geom;

namespace PgmStudio.Api.Services;

/// <summary>
/// Whether one block can hold a thing placed into it, read off the scan's vertical segments: the block itself
/// clear, and a solid block on one of its six faces for the placement to go against. A monument is the block a
/// player puts a wool into, so the <c>block-seat</c> route and the intent gate ask this one read.
/// <para>Each run's whole span is read rather than its top, because a Y inside a solid run is the case the two
/// differ on: the floor below it is a real floor and the block is still occupied.</para>
/// </summary>
public static class BlockSeats
{
    public static async Task<BlockSeatDto> ReadAsync(
        FeatureData features, long mapId, int x, int y, int z, CancellationToken ct)
    {
        var block = new BlockPlace(x, y, z);
        var touching = BlockStep.Faces.Select(step => step.From(block)).ToList();
        int[] xs = [.. touching.Select(at => at.X).Distinct()], zs = [.. touching.Select(at => at.Z).Distinct()];
        var columns = await features.SegmentRowsAsync(mapId,
            rows => rows.Where(run => xs.Contains(run.WorldX) && zs.Contains(run.WorldZ)), ct);

        bool Solid(BlockPlace at) => columns.Any(
            run => run.WorldX == at.X && run.WorldZ == at.Z && run.WorldYStart <= at.Y && at.Y <= run.WorldYEnd);

        var scanned = columns.Any(run => run.WorldX == x && run.WorldZ == z);
        return new BlockSeatDto(scanned, !Solid(block), touching.Any(Solid), Solid((x, y - 1, z)));
    }
}
