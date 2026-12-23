using PgmStudio.Geom;

namespace PgmStudio.Pgm;

/// <summary>
/// Fills in the derived <see cref="Region.Bounds2d"/> for compound/transform regions when
/// reconstructing a map from storage. The XML parser computes these at parse time
/// (<c>RegionParser</c>), but a DB round-trip only persists primitive bounds — so after rebuilding
/// the registry we recompute union/negative/complement/intersect (union of children),
/// mirror (reflect the source AABB) and translate (offset the source AABB). The parser takes its bounds from
/// the same three operations.
/// </summary>
public static class RegionBoundsDeriver
{
    public static void Derive(IReadOnlyDictionary<string, Region> registry)
    {
        // Compounds nest, so iterate to a fixpoint (children resolved before their parents).
        for (var pass = 0; pass < 64; pass++)
        {
            var changed = false;
            foreach (var region in registry.Values)
            {
                if (region.Bounds2d is not null) continue;
                var b = region.Type switch
                {
                    "union" or "negative" or "complement" or "intersect" => Union(region.Children, registry),
                    "mirror" => MirrorBounds(region, registry),
                    "translate" => TranslateBounds(region, registry),
                    _ => null,
                };
                if (b is not null) { region.Bounds2d = b; changed = true; }
            }
            if (!changed) break;
        }
    }

    /// <summary>The box round the bounds of every child region that has any; null where none has.</summary>
    public static Rectangle? Union(IEnumerable<string>? childIds, IReadOnlyDictionary<string, Region> registry)
        => (childIds ?? []).Select(cid => registry.GetValueOrDefault(cid)?.Bounds2d).OfType<Rectangle>().ToList() is { Count: > 0 } held
            ? Rectangle.Around(held) : null;

    private static Rectangle? MirrorBounds(Region m, IReadOnlyDictionary<string, Region> registry)
        => m.SourceId is { } sid && registry.GetValueOrDefault(sid)?.Bounds2d is { } b
            ? Mirror(b, m.NormalX ?? 0, m.NormalZ ?? 0, m.OriginX ?? 0, m.OriginZ ?? 0)
            : null;

    private static Rectangle? TranslateBounds(Region t, IReadOnlyDictionary<string, Region> registry)
        => t.SourceId is { } sid && registry.GetValueOrDefault(sid)?.Bounds2d is { } b
            ? b.Shifted(t.OffsetX ?? 0, t.OffsetZ ?? 0)
            : null;

    /// <summary>The box reflected across a PGM mirror plane through Symmetry, an unbounded side kept unbounded where it cannot turn.</summary>
    public static Rectangle Mirror(Rectangle b, double nx, double nz, double ox, double oz)
    {
        if (double.IsInfinity(b.MinX) || double.IsInfinity(b.MinZ) || double.IsInfinity(b.MaxX) || double.IsInfinity(b.MaxZ))
        {
            if (nz == 0 && nx != 0) return Turn.FlipX.RectAbout(b, ox, oz);
            if (nx == 0 && nz != 0) return Turn.FlipZ.RectAbout(b, ox, oz);
            return Rectangle.Spanning(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        }
        var c = new[]
        {
            Reflection.Point(b.MinX, b.MinZ, nx, nz, ox, oz),
            Reflection.Point(b.MinX, b.MaxZ, nx, nz, ox, oz),
            Reflection.Point(b.MaxX, b.MinZ, nx, nz, ox, oz),
            Reflection.Point(b.MaxX, b.MaxZ, nx, nz, ox, oz),
        };
        return Rectangle.Around(c);
    }
}
