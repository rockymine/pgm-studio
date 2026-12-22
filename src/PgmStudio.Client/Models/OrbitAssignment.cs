using PgmStudio.Geom;

namespace PgmStudio.Client.Models;

/// <summary>Gives each image of a drawn rectangle to the anchor it covers.</summary>
public static class OrbitAssignment
{
    /// <summary>An identified point the orbit assigns to (a spawn → its team; a wool spawn → its wool).</summary>
    public readonly record struct Anchor(string Id, double X, double Z);

    /// <summary>An assigned rectangle: the identity that owns it + its block-rounded bounds.</summary>
    public readonly record struct Zone(string Id, double MinX, double MinZ, double MaxX, double MaxZ);

    /// <summary>One identity's multi-rect footprint after orbit: the owning anchor + its rectangles.</summary>
    public readonly record struct ZoneSet(string Id, List<Zone> Rects);

    /// <summary>One set of rectangles for each image whose first rectangle covers an anchor not yet taken.</summary>
    public static List<ZoneSet> ByCoveredAnchorSet(
        IReadOnlyList<(double MinX, double MinZ, double MaxX, double MaxZ)> rects,
        Fold fold, IReadOnlyList<Anchor> anchors)
    {
        var result = new List<ZoneSet>();
        if (rects.Count == 0) return result;
        var taken = new HashSet<string>();
        for (var k = 0; k < fold.Order; k++)
        {
            var images = rects.Select(r => Transform(r, fold, k)).ToList();
            var (pMinX, pMinZ, pMaxX, pMaxZ) = images[0];   // the primary keys the owner by coverage
            var hit = anchors.FirstOrDefault(a =>
                !taken.Contains(a.Id) && a.X >= pMinX && a.X <= pMaxX && a.Z >= pMinZ && a.Z <= pMaxZ);
            if (hit.Id is null) continue;   // default(Anchor) → the primary image covers no free anchor
            taken.Add(hit.Id);
            result.Add(new ZoneSet(hit.Id, images.Select(i => new Zone(hit.Id, i.MinX, i.MinZ, i.MaxX, i.MaxZ)).ToList()));
        }
        return result;
    }

    // Transform a rect by orbit step k (k=0 is identity) and snap its bounds to the block grid.
    private static (double MinX, double MinZ, double MaxX, double MaxZ) Transform(
        (double MinX, double MinZ, double MaxX, double MaxZ) r, Fold fold, int k)
    {
        var t = fold.Image(new Rectangle(r.MinX, r.MinZ, r.MaxX, r.MaxZ), k);
        return (Math.Round(t.MinX), Math.Round(t.MinZ), Math.Round(t.MaxX), Math.Round(t.MaxZ));
    }
}
