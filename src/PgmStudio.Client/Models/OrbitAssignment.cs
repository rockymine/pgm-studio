using PgmStudio.Geom;

namespace PgmStudio.Client.Models;

/// <summary>Gives each image of a drawn rectangle to the anchor it covers.</summary>
public static class OrbitAssignment
{
    /// <summary>An identified point the orbit assigns to (a spawn → its team; a wool spawn → its wool).</summary>
    public readonly record struct Anchor(string Id, double X, double Z);

    /// <summary>One identity's multi-rect footprint after orbit: the owning anchor + its block-rounded rectangles.</summary>
    public readonly record struct ZoneSet(string Id, List<Rectangle> Rects);

    /// <summary>One set of rectangles for each image whose first rectangle covers an anchor not yet taken.</summary>
    public static List<ZoneSet> ByCoveredAnchorSet(IReadOnlyList<Rectangle> rects, Fold fold, IReadOnlyList<Anchor> anchors)
    {
        var result = new List<ZoneSet>();
        if (rects.Count == 0) return result;
        var taken = new HashSet<string>();
        for (var k = 0; k < fold.Order; k++)
        {
            var images = rects.Select(rect => fold.Image(rect, k).Rounded()).ToList();
            var hit = anchors.FirstOrDefault(anchor => !taken.Contains(anchor.Id) && images[0].Contains(anchor.X, anchor.Z));
            if (hit.Id is null) continue;   // default(Anchor) → the primary image covers no free anchor
            taken.Add(hit.Id);
            result.Add(new ZoneSet(hit.Id, images));
        }
        return result;
    }
}
