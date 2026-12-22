using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>Lays strokes: paving and paint along a drawn line.</summary>
public static class StrokeOperations
{
    /// <summary>Lays a stroke and its copies into the surface they cross.</summary>
    public static void Stroke(DressingSite site, PropCopies<StrokeProp> copies)
    {
        var (context, path) = (site.Context, copies.Prop);
        if (path.Points.Count < 2) return;
        var ground = context.GroundFor(path);
        var claims = site.Claims(copies, path.ClaimsGround ? StampParts.Paving : null);
        var laying = new Laying(site.World);
        var stroke = StrokeFill.Cells(path.Points, path.Radius, path.Style, path.Coverage, path.Seed,
            path.Wander, path.WanderLength, path.Ends).ToList();
        var laid = new List<List<(int X, int Z)>>();
        foreach (var (piece, carry) in copies.Pieces.Zip(copies.Carries))
        {
            var cells = new List<(int X, int Z)>();
            laid.Add(cells);
            foreach (var cell in stroke)
            {
                var (x, z) = carry.ToMap((cell.X, cell.Z));
                if (context.KeptClearAt(x, z) == KeepOut.Structure) continue;
                if (!ground.TryGetValue((x, z), out var top) || top < 1) continue;
                if (DressingPalette.IsStamp(laying.GetBlock(x, top - 1, z).Id)) continue;
                var (id, data) = path.Pave.Resolve(new BucketContext(x, top - 1, z, TerrainBucket.Surface, 0)
                    { Sample = context.Symmetry.Canonical(x, z), Turn = carry.Turn });
                laying.Set(piece.Id, x, top - 1, z, id, data, claims.Part);
                if (path.ClaimsGround) claims.Claim(x, z);
                cells.Add((x, z));
            }
            if (piece.Shape is { } line && line.Centreline().Count > 0) site.Log.List(piece);
        }
        laying.Lay(site.Log, BuildOperations.Overlay);
        site.Place(copies, new PlacedCopies(laid.Sum(cells => cells.Count), laid), listed: false);
        if (path.ClaimsGround) site.Roads.AddRange(laid.Where(cells => cells.Count > 0).Select(cells => (path.Id, (IReadOnlyList<(int X, int Z)>)cells)));
    }
}
